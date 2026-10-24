using System.Collections.Generic;
using System.Linq;
using R3;

// 戦闘中に存在する全てのHpStopperについて、解除条件をいつ評価し、いつ解除を確定させるかを担うModel。
// 解除は予約(被弾時)と確定(モーション完了後)の2段階に分かれており、このクラスが両方の入口になる。
// 評価をCharacterStatus自身に持たせなかったのは、解除条件が「受けた攻撃の属性」という、キャラクター自身の
// 状態ではない外部情報を必要とするため。CharacterStatusは他システムへの依存を持たない純粋な状態保持クラス
// として保たれており、そこにアビリティ実行の文脈を持ち込まずに済むよう、判定の駆動だけを別クラスへ切り出している。
public class HpStopperManager
{
    public HpStopperManager(BattleMemberManager battleMemberManager, AbilityMotionState abilityMotionState)
    {
        _characters = battleMemberManager.Characters;
        abilityMotionState.OnMotionRequested.Subscribe(OnMotionRequested);
    }

    readonly IReadOnlyList<CharacterStatus> _characters;

    // アビリティの攻撃対象に含まれる敵のうち、未解除のストッパーを持つものについて解除条件を評価し、
    // 満たしていれば予約を立てる(まだ確定しない)。AbilityMotionState.OnMotionRequestedはダメージがHPへ
    // 反映される前に発火するため、この時点で予約を立てても契機になった攻撃のダメージはまだStopHpで止まる
    //
    // HPがまだStopHpに達していない(=ストッパーがまだ発動していない)間は、解除条件の評価自体を行わない。
    // これが無いと、大ダメージの一撃でHPがStopHpを飛び越えて減る(この一撃自体はApplyDamage側でStopHpに
    // クランプされる)ケースで、まだ一度もHPがStopHpに達していないのに同じ一撃で解除条件まで満たして
    // しまい、プレイヤーが「止まった」ことを一度も見ないまま解除される、という見え方になってしまう。
    // ここでのCurrentHpはこのモーションのダメージ反映(NotifyHit)より前の値、つまり前回までの結果である点に注意
    void OnMotionRequested(AbilityMotionRequest request)
    {
        var attack = new HpStopperAttackInfo(request.Attribute, request.AttackType);
        // 回復ヒットの対象は攻撃を受けていないので、解除条件の評価対象にしない
        var targets = request.Hits.SelectMany(hit => hit.TargetDamages.Where(td => !td.IsHeal).Select(td => td.Target)).Distinct();
        foreach (var target in targets)
        {
            var stopper = target.HpStopper;
            if (stopper == null || target.CurrentHp.CurrentValue > stopper.StopHp) continue;
            stopper.MarkPendingReleaseIfSatisfied(target, attack);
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
                character.HpStopper = character.HpStopperQueue.Count > 0 ? character.HpStopperQueue.Dequeue() : null;
            }
        }
        return messages;
    }
}
