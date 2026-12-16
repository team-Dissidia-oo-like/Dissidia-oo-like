using System.Collections.Generic;
using System.Linq;

// 敵ギミック「HPストッパー」のランタイム状態。CharacterStatusが1体につき1つだけ保持する。
// 解除は「予約(HasPendingRelease)」と「確定(IsReleased)」の2段階に分かれている。
// 解除の契機になった攻撃のダメージ自体はストッパーに止められ、通るのは次の攻撃からという仕様のため、
// 条件を満たした瞬間にIsReleasedを立ててしまうと同じアビリティのダメージが下限を割り込んでしまう。
// 予約と確定を分け、確定をBattleLoopがモーション完了後に行うことでこれを防いでいる。
//
// 発動(HasActivated、HPが初めてStopHpに達したタイミング)についても、解除と同じ通知の仕組みを
// 使って別メッセージを表示する。発動していないうちは解除条件の評価自体が始まらないため
// (HpStopperManager.OnMotionRequested参照)、プレイヤーには「突然ダメージが反映されなくなった」
// ように見えてしまう。この発動通知でその瞬間を明示する。
//
// 発動後に受けた属性ごとのヒット数の累計もここで持つ。解除条件アセットは複数の敵・段で共有されるため、
// アセット側に累計を持たせると別の敵の被弾と混ざる(D-282)
public class HpStopper
{
    // releaseConditions: すべて満たしたときだけ解除する(AND。D-283)。null要素は無視する
    // defenseMultiplier: 止まっている間、素の防御力に掛ける倍率(1なら変えない。D-284)
    // stageIndex: EnemyDataAsset.HpStoppersの並び順での位置(0始まり)。敵AIの発動条件が段を見分けるのに使う(D-286)
    public HpStopper(int stopHp, IEnumerable<HpStopperReleaseCondition> releaseConditions, string activationMessage, string releaseMessage,
        float defenseMultiplier = 1f, int stageIndex = 0)
    {
        StopHp = stopHp;
        _releaseConditions = (releaseConditions ?? Enumerable.Empty<HpStopperReleaseCondition>()).Where(c => c != null).ToArray();
        ActivationMessage = activationMessage;
        ReleaseMessage = releaseMessage;
        DefenseMultiplier = defenseMultiplier;
        StageIndex = stageIndex;
    }

    public int StopHp { get; }
    public string ActivationMessage { get; }
    public string ReleaseMessage { get; }
    public float DefenseMultiplier { get; }
    public int StageIndex { get; }
    public bool IsReleased { get; private set; }
    public bool HasPendingRelease { get; private set; }
    public bool HasActivated { get; private set; } // HPが一度でもStopHpに達したかどうか。一度trueになったら戻らない
    public bool HasPendingActivationNotice { get; private set; } // 発動はしたが、まだ発動通知を行っていない
    // 止まっている(発動済みで、解除が確定していない)かどうか。解除の予約中もまだ止まっているとみなす
    public bool IsActive => HasActivated && !IsReleased;

    readonly HpStopperReleaseCondition[] _releaseConditions;
    readonly Dictionary<AttributeType, int> _attributeHitCounts = new();

    // HPがStopHpに達した(=発動した)瞬間に一度だけtrueを返す。CharacterStatus.ApplyDamageが、
    // HP反映後の値がStopHp以下になったタイミングで毎回呼ぶが、既に発動済みなら何もしない
    public bool TryActivate()
    {
        if (HasActivated) return false;
        HasActivated = true;
        HasPendingActivationNotice = true;
        return true;
    }

    // 発動通知の未処理フラグを取り出して降ろす。HpStopperManagerがターン終了時に呼び、
    // 通知が1回だけ行われるようにする
    public bool ConsumePendingActivationNotice()
    {
        if (!HasPendingActivationNotice) return false;
        HasPendingActivationNotice = false;
        return true;
    }

    // 発動後に受けたヒット数を属性ごとに足し、足した後の累計を返す。HpStopperManagerが解除条件の評価の前に呼ぶ
    public int AddAttributeHits(AttributeType attribute, int hitCount)
    {
        _attributeHitCounts.TryGetValue(attribute, out var current);
        var total = current + hitCount;
        _attributeHitCounts[attribute] = total;
        return total;
    }

    // 属性ヒット数の解除条件を持つ段の「現在の回数/必要な回数」を返す。現在の回数は発動後のヒットだけを数え、必要回数で上限を掛ける。
    // そのような条件を持たない段はnullを返す(複数あれば最初の1つを使う)
    public (int Current, int Required)? GetHitCountProgress()
    {
        var condition = _releaseConditions.OfType<AttributeHitCountReleaseCondition>().FirstOrDefault();
        if (condition == null) return null;
        _attributeHitCounts.TryGetValue(condition.Attribute, out var current);
        return (System.Math.Min(current, condition.Count), condition.Count);
    }

    // 解除条件をすべて満たしていれば解除を予約する(まだ確定しない)。既に予約済み・確定済みなら何もしない。
    // 条件が1つも無い段は解除しない(BattleMemberManagerはそもそもそういう段を作らない)
    public void MarkPendingReleaseIfSatisfied(CharacterStatus owner, HpStopperAttackInfo attack)
    {
        if (IsReleased || HasPendingRelease) return;
        if (_releaseConditions.Length == 0) return;
        if (_releaseConditions.All(c => c.ShouldRelease(owner, attack)))
        {
            HasPendingRelease = true;
        }
    }

    // 予約済みの解除を確定させる。確定したらtrueを返す(予約が無ければ何もせずfalseを返す)
    public bool CommitPendingRelease()
    {
        if (!HasPendingRelease) return false;
        IsReleased = true;
        HasPendingRelease = false;
        return true;
    }

    // HP反映時のクランプ下限値。未解除ならStopHp、解除済みなら0
    public int GetHpFloor() => IsReleased ? 0 : StopHp;

    // 止まっている間に足す防御力。素の防御力×(倍率−1)。発動時と確定時で同じ量になるよう、素の値から求める(D-285と同じ考え方)
    public float GetDefenseBonus(float baseDefense) => baseDefense * (DefenseMultiplier - 1f);
}
