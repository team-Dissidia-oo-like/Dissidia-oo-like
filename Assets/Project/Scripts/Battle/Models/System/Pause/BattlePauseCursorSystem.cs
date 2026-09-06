using R3;

// BattleInputの入力イベント(OnCancelEvent/OnPauseMoveEvent/OnPauseConfirmEvent/OnPauseCancelEvent)を
// 購読し、ポーズの開始/再開/メニュー操作へ変換するクラス。既存のBattleCursorSystemと対になる位置付け。
public class BattlePauseCursorSystem
{
    public BattlePauseCursorSystem(
        BattleInput battleInput,
        BattleMenuManager battleMenuManager,
        BattlePauseState battlePauseState,
        BattlePauseMenuManager battlePauseMenuManager)
    {
        // 味方ターゲット選択中(State B)はEscを既存のCancelAllySelect優先とし、ポーズは開始しない
        battleInput.OnCancelEvent.Subscribe(_ =>
        {
            if (battleMenuManager.IsSelectingAlly.CurrentValue) return;
            battlePauseState.Pause();
        });

        battleInput.OnPauseMoveEvent.Subscribe(battlePauseMenuManager.MoveCursor);
        battleInput.OnPauseConfirmEvent.Subscribe(_ => battlePauseMenuManager.Confirm());
        battleInput.OnPauseCancelEvent.Subscribe(_ => battlePauseMenuManager.Cancel());
    }
}
