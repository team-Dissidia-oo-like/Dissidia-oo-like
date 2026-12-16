using R3;

// 戦闘の勝敗が確定したかどうか、確定した場合はどちらが勝利したかを保持する。
// 初期値null(未確定)で保持し、Notifyが呼ばれるとその値に切り替わる。
// あわせて、勝敗演出(登場アニメーション)が再生完了したかどうかも保持する。
public class BattleResultState
{
    readonly ReactiveProperty<BattleResult?> _result = new(null);
    public ReadOnlyReactiveProperty<BattleResult?> Result => _result;

    readonly ReactiveProperty<bool> _isPresentationComplete = new(false);
    public ReadOnlyReactiveProperty<bool> IsPresentationComplete => _isPresentationComplete;

    // BattleInitializer.StartAsyncがBattleLoop.RunAsyncの戻り値を受けて呼ぶ
    public void Notify(BattleResult result) => _result.Value = result;

    // BattleResult_ParentViewが登場アニメーション再生完了時に呼ぶ。
    // これがtrueになるまでは、BattleResultManagerは決定入力を受け付けない。
    public void NotifyPresentationComplete() => _isPresentationComplete.Value = true;
}
