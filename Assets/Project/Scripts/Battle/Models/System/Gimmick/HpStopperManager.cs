using System.Collections.Generic;
using System.Linq;
using R3;
using UnityEngine;

// 戦闘中に存在する全てのHpStopperについて、解除条件をいつ評価し、いつ解除を確定させるかを担うModel。
// 解除は予約(被弾時)と確定(モーション完了後)の2段階に分かれており、このクラスが両方の入口になる。
// 評価をCharacterStatus自身に持たせなかったのは、解除条件が「受けた攻撃の属性」という、キャラクター自身の
// 状態ではない外部情報を必要とするため。CharacterStatusは他システムへの依存を持たない純粋な状態保持クラス
// として保たれており、そこにアビリティ実行の文脈を持ち込まずに済むよう、判定の駆動だけを別クラスへ切り出している。
public class HpStopperManager
{
    // statusEffectManager: 解除条件へ渡す、攻撃者・持ち主の状態効果のビューを取り出す先(D-281)。nullなら状態効果のビューもnullで渡す
    // fullHealEffectPrefab: 解除時の全回復で各味方の位置に出す演出(TrapEffect_View付き)。省略時(null)は演出なしで回復だけ行う
    public HpStopperManager(BattleMemberManager battleMemberManager, AbilityMotionState abilityMotionState, StatusEffectManager statusEffectManager, GameObject fullHealEffectPrefab = null)
    {
        _characters = battleMemberManager.Characters;
        _statusEffectManager = statusEffectManager;
        _fullHealEffectPrefab = fullHealEffectPrefab;
        abilityMotionState.OnMotionRequested.Subscribe(OnMotionRequested);
        abilityMotionState.OnAdditionalEffectApplied.Subscribe(_ => ReevaluateAfterAdditionalEffect());
    }

    // 解除時の全回復で味方1人あたりに与える回復量。実HPはCharacterStatus.ApplyHealが最大HPでクランプするので、
    // 最大HPがこれ以下のキャラは必ず全回復する(全PlayerDataAssetのHPがこれ以下であることはテストで検査している)。
    // 「最大HP − 現在HP」を計算せず一律の値にしているのは、満タンの味方にも同じ「999」の回復を見せる演出のため
    public const int FullHealAmount = 999;

    readonly IReadOnlyList<CharacterStatus> _characters;
    readonly StatusEffectManager _statusEffectManager;
    readonly GameObject _fullHealEffectPrefab;

    // 直近の要求で評価した攻撃(対象・ストッパーと、要求時点で集めた値)。追加効果の発動直後にもう一度評価するために持つ。
    // 次の要求で入れ替わる
    readonly List<RecordedAttack> _lastAttacks = new();
    string _lastActorId;

    readonly struct RecordedAttack
    {
        public readonly CharacterStatus Target;
        public readonly HpStopper Stopper;
        public readonly HpStopperAttackInfo Attack;

        public RecordedAttack(CharacterStatus target, HpStopper stopper, HpStopperAttackInfo attack)
        {
            Target = target;
            Stopper = stopper;
            Attack = attack;
        }
    }

    // アビリティの攻撃対象に含まれる敵のうち、未解除のストッパーを持つものについて解除条件を評価し、
    // 満たしていれば予約を立てる(まだ確定しない)。AbilityMotionState.OnMotionRequestedはダメージがHPへ
    // 反映される前に発火するため、この時点で予約を立てても契機になった攻撃のダメージはまだStopHpで止まる
    //
    // HPがまだStopHpに達していない(=ストッパーがまだ発動していない)間は、解除条件の評価自体を行わない。
    // これが無いと、大ダメージの一撃でHPがStopHpを飛び越えて減る(この一撃自体はApplyDamage側でStopHpに
    // クランプされる)ケースで、まだ一度もHPがStopHpに達していないのに同じ一撃で解除条件まで満たして
    // しまい、プレイヤーが「止まった」ことを一度も見ないまま解除される、という見え方になってしまう。
    // ここでのCurrentHpはこのモーションのダメージ反映(NotifyHit)より前の値、つまり前回までの結果である点に注意。
    // 同じ理由で、属性ごとのヒット数の累計(HpStopper.AddAttributeHits)も止まった後の攻撃からしか数えない
    void OnMotionRequested(AbilityMotionRequest request)
    {
        // 回復ヒットは攻撃を受けていないので、評価の対象にもダメージ・ヒット数の集計にも入れない
        var damages = request.Hits.SelectMany(hit => hit.TargetDamages.Where(td => !td.IsHeal)).ToList();
        var attackerBuffState = _statusEffectManager?.GetBuffState(request.ActorId);
        _lastAttacks.Clear();
        _lastActorId = request.ActorId;
        foreach (var target in damages.Select(td => td.Target).Distinct())
        {
            var stopper = target.HpStopper;
            if (stopper == null || target.CurrentHp.CurrentValue > stopper.StopHp) continue;

            var targetDamages = damages.Where(td => td.Target == target).ToList();
            var hitCount = targetDamages.Count;
            var cumulativeHitCount = stopper.AddAttributeHits(request.Attribute, hitCount);
            var attack = new HpStopperAttackInfo(request.Attribute, request.AttackType, targetDamages.Sum(td => td.Damage), hitCount,
                cumulativeHitCount, attackerBuffState, _statusEffectManager?.GetBuffState(target.Id));
            stopper.MarkPendingReleaseIfSatisfied(target, attack);
            _lastAttacks.Add(new RecordedAttack(target, stopper, attack));
        }
    }

    // 追加効果(ミラージュスワップの入れ替えなど)が発動した直後に、直近の要求で評価した攻撃をもう一度評価する。
    // 状態効果だけを発動後のものに取り直し、ダメージ・ヒット数・累計は要求時点の値をそのまま使う(累計を二重に足さない)。
    // 要求時点で予約済みの段は予約したまま。バフ・デバフの付き方を、プレイヤーがUIで見ている状態に合わせるため
    void ReevaluateAfterAdditionalEffect()
    {
        var attackerBuffState = _statusEffectManager?.GetBuffState(_lastActorId);
        foreach (var recorded in _lastAttacks)
        {
            var a = recorded.Attack;
            var attack = new HpStopperAttackInfo(a.Attribute, a.AttackType, a.TotalDamage, a.HitCount, a.CumulativeAttributeHitCount,
                attackerBuffState, _statusEffectManager?.GetBuffState(recorded.Target.Id));
            recorded.Stopper.MarkPendingReleaseIfSatisfied(recorded.Target, attack);
        }
    }

    // 各キャラクターのHpStopperについて、今回のターンで新たに発動(HPが初めてStopHpに達した)ものの
    // ActivationMessageを集めて返す(該当が無ければ空リスト)。HpStopper.TryActivateはCharacterStatus.
    // ApplyDamage(=NotifyHitのタイミング)で呼ばれるが、通知はCommitPendingReleasesと同じくBattleLoopが
    // モーション完了後にまとめて行う(合計ダメージポップアップの消滅待ちと足並みを揃えるため)
    public IReadOnlyList<string> CollectActivationMessages()
    {
        var messages = new List<string>();
        foreach (var character in _characters)
        {
            var stopper = character.HpStopper;
            if (stopper != null && stopper.ConsumePendingActivationNotice())
            {
                messages.Add(stopper.ActivationMessage);
            }
        }
        return messages;
    }

    // 各キャラクターの予約済み解除を確定させ、確定した敵のReleaseMessageを集めて返す(該当が無ければ空リスト)。
    // 通知演出の要求(HpStopperReleaseNoticeState.RequestNoticeの呼び出し)はこのクラスの責務に含まない。
    // 解除確定と通知表示の開始タイミングを分離し、表示を始める前に終了時合計ダメージポップアップの消滅を
    // 待てるようにするため。メッセージをどう使うかは呼び出し元のBattleLoopに委ねる
    //
    // 段階式ストッパー: 確定した段の次に控えている段があれば、HpStopperQueueから取り出して即座に
    // HpStopperへ差し替える(=次の段がアクティブになる)。次の段の評価は次回以降のOnMotionRequestedから
    // 始まるため、この確定と同じモーション内の後続ヒットに影響することは無い
    public IReadOnlyList<string> CommitPendingReleases()
    {
        var messages = new List<string>();
        foreach (var character in _characters)
        {
            var stopper = character.HpStopper;
            if (stopper != null && stopper.CommitPendingRelease())
            {
                messages.Add(stopper.ReleaseMessage);
                character.ReleaseHpStopperDefense(stopper); // 止まっている間の防御力倍率の分を戻してから次の段へ(D-284)
                character.HpStopper = character.HpStopperQueue.Count > 0 ? character.HpStopperQueue.Dequeue() : null;
            }
        }
        return messages;
    }

    // ストッパー解除時の全回復の要求を作る(HPはまだ変えない。反映は通常のアビリティと同じくNotifyHitの時点)。
    // 対象は生存しているプレイヤー側のキャラ全員で、1ヒットに全員分の回復(FullHealAmount)を入れる。戦闘不能の味方は蘇生しない。
    // ステート名を空にしてトラップ・風の恵みと同じ経路(行為者のモーションを出さず、EffectPrefabを対象の位置に出す)で再生させる。
    // 技名も空にして、Viewに技名表示を出させない(同時に出る解除通知と重ならないように)。
    // 生存している味方が1人もいなければnullを返す
    public AbilityMotionRequest? CreateFullHealRequest()
    {
        var targetDamages = _characters
            .Where(c => c.Team == CharacterTeam.Player && c.IsAlive)
            .Select(c => new AbilityHitTargetDamage(c, FullHealAmount, isHeal: true))
            .ToList();
        if (targetDamages.Count == 0) return null;

        var hits = new List<AbilityHit> { new AbilityHit(targetDamages) };
        // 属性・攻撃種別は回復の要求では参照されない(HPストッパーの解除判定は回復ヒットを見ない)
        return new AbilityMotionRequest(string.Empty, string.Empty, string.Empty, hits, AttributeType.None, AttackType.Melee, effectPrefab: _fullHealEffectPrefab);
    }
}
