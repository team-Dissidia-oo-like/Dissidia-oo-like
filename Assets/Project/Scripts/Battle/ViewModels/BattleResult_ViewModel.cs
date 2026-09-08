using R3;

// BattleResultState.Resultを中継する薄いViewModel。BattlePause_ViewModelと同型。
// 値の意味付け(WIN/LOSEどちらを表示するか)はView側(BattleResult_ParentView)に委ねる。
// 逆方向(View→State)にNotifyPresentationComplete()の中継も担う。
public class BattleResult_ViewModel
{
    readonly BattleResultState _battleResultState;

    public BattleResult_ViewModel(BattleResultState battleResultState)
    {
        _battleResultState = battleResultState;
        Result = battleResultState.Result.ToReadOnlyReactiveProperty();
    }

    public ReadOnlyReactiveProperty<BattleResult?> Result { get; }

    // BattleResult_ParentViewが登場アニメーション再生完了時に呼ぶ。BattleResultManagerの決定入力受付を解禁する
    public void NotifyPresentationComplete() => _battleResultState.NotifyPresentationComplete();
}
