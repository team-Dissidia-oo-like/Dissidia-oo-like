using R3;

// BattlePauseState/BattlePauseMenuManagerの値をViewへそのまま中継する薄いViewModel。
public class BattlePause_ViewModel
{
    public BattlePause_ViewModel(BattlePauseState battlePauseState, BattlePauseMenuManager battlePauseMenuManager)
    {
        IsPaused = battlePauseState.IsPaused.ToReadOnlyReactiveProperty();
        State = battlePauseMenuManager.State.ToReadOnlyReactiveProperty();
        CursorIndex = battlePauseMenuManager.CursorIndex.ToReadOnlyReactiveProperty();
    }

    public ReadOnlyReactiveProperty<bool> IsPaused { get; }
    public ReadOnlyReactiveProperty<BattlePauseMenuState> State { get; }
    public ReadOnlyReactiveProperty<int> CursorIndex { get; }
}
