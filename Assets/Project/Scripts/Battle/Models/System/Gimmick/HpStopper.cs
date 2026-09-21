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
public class HpStopper
{
    public HpStopper(int stopHp, HpStopperReleaseCondition releaseCondition, string activationMessage, string releaseMessage)
    {
        StopHp = stopHp;
        _releaseCondition = releaseCondition;
        ActivationMessage = activationMessage;
        ReleaseMessage = releaseMessage;
    }

    public int StopHp { get; }
    public string ActivationMessage { get; }
    public string ReleaseMessage { get; }
    public bool IsReleased { get; private set; }
    public bool HasPendingRelease { get; private set; }
    public bool HasActivated { get; private set; } // HPが一度でもStopHpに達したかどうか。一度trueになったら戻らない
    public bool HasPendingActivationNotice { get; private set; } // 発動はしたが、まだ発動通知を行っていない

    readonly HpStopperReleaseCondition _releaseCondition;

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
