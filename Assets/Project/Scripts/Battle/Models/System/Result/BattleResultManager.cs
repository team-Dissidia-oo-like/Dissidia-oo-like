using R3;

// BattleInputのOnFireEvent(通常はアビリティ選択の決定入力)を購読し、BattleResultState.Resultに
// 値が入っている(=勝敗確定済み)場合のみBattleResultService.ReturnToEditを呼ぶ。
// 誰からも依存注入されないため、BattlePauseCursorSystemと同様BattleLifetimeScopeのRegisterBuildCallbackで
// 明示的にResolveし構築を強制する必要がある。
public class BattleResultManager
{
    public BattleResultManager(
        BattleInput battleInput,
        BattleResultState battleResultState,
        BattleResultService battleResultService)
    {
        battleInput.OnFireEvent.Subscribe(_ =>
        {
            if (battleResultState.Result.CurrentValue is null) return;
            battleResultService.ReturnToEdit();
        });
    }
}
