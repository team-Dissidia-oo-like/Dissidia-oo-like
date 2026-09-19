// 敵ギミック「HPストッパー」のランタイム状態。CharacterStatusが1体につき1つだけ保持する。
// 解除は「予約(HasPendingRelease)」と「確定(IsReleased)」の2段階に分かれている。
// 解除の契機になった攻撃のダメージ自体はストッパーに止められ、通るのは次の攻撃からという仕様のため、
// 条件を満たした瞬間にIsReleasedを立ててしまうと同じアビリティのダメージが下限を割り込んでしまう。
// 予約と確定を分け、確定をBattleLoopがモーション完了後に行うことでこれを防いでいる。
public class HpStopper
{
    public HpStopper(int stopHp, HpStopperReleaseCondition releaseCondition, string releaseMessage)
    {
        StopHp = stopHp;
        _releaseCondition = releaseCondition;
        ReleaseMessage = releaseMessage;
    }

    public int StopHp { get; }
    public string ReleaseMessage { get; }
    public bool IsReleased { get; private set; }
    public bool HasPendingRelease { get; private set; }

    readonly HpStopperReleaseCondition _releaseCondition;

    // 解除条件を満たしていれば解除を予約する(まだ確定しない)。既に予約済み・確定済みなら何もしない
    public void MarkPendingReleaseIfSatisfied(CharacterStatus owner, HpStopperAttackInfo attack)
    {
        if (IsReleased || HasPendingRelease) return;
        if (_releaseCondition.ShouldRelease(owner, attack))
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
}
