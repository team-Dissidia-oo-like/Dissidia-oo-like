using R3;

// BattleInputのOnFireEvent(通常はアビリティ選択の決定入力)を購読し、BattleResultState.Resultに
// 値が入っており(=勝敗確定済み)、かつ登場アニメーションの再生が完了している場合のみ
// BattleResultService.ReturnToEditを呼ぶ。演出再生中に決定入力でシーン遷移してしまわないようにするため。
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
            if (!battleResultState.IsPresentationComplete.CurrentValue) return;
            _onConfirmed.OnNext(Unit.Default);
            battleResultService.ReturnToEdit();
        });
    }

    // 結果画面の確定が受け付けられたとき流す
    readonly Subject<Unit> _onConfirmed = new();
    public Observable<Unit> OnConfirmed => _onConfirmed;
}
