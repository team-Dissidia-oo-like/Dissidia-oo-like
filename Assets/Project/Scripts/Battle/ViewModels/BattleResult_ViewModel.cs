using R3;

// BattleResultState.Resultをそのまま中継するだけの薄いViewModel。BattlePause_ViewModelと同型。
// 値の意味付け(WIN/LOSEどちらを表示するか)はView側(BattleResult_ParentView)に委ねる。
public class BattleResult_ViewModel
{
    public BattleResult_ViewModel(BattleResultState battleResultState)
    {
        Result = battleResultState.Result.ToReadOnlyReactiveProperty();
    }

    public ReadOnlyReactiveProperty<BattleResult?> Result { get; }
}
