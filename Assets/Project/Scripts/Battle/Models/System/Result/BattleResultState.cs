using R3;

// 戦闘の勝敗が確定したかどうか、確定した場合はどちらが勝利したかを保持する。
// 初期値null(未確定)で保持し、Notifyが呼ばれるとその値に切り替わる。
public class BattleResultState
{
    readonly ReactiveProperty<BattleResult?> _result = new(null);
    public ReadOnlyReactiveProperty<BattleResult?> Result => _result;

    // BattleInitializer.StartAsyncがBattleLoop.RunAsyncの戻り値を受けて呼ぶ
    public void Notify(BattleResult result) => _result.Value = result;
}
