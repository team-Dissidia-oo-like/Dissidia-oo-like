using System.Collections.Generic;
using R3;

// BattleMenuManager/BattleCursorSystemの値をViewへそのまま中継する薄いViewModel。
// 味方ターゲット選択(SingleAlly)に対応するViewは今回未実装のため、AllyTargetSelectElements/AllyTargetCursorIndexは公開しない。
public class BattleMenu_ViewModel
{
    readonly BattleMenuManager _battleMenuManager;

    public BattleMenu_ViewModel(BattleMenuManager battleMenuManager, BattleCursorSystem battleCursorSystem)
    {
        _battleMenuManager = battleMenuManager;

        AbilitySelectElements = battleMenuManager.AbilitySelectElements.ToReadOnlyReactiveProperty();
        EnemyTargetSelectElements = battleMenuManager.EnemyTargetSelectElements.ToReadOnlyReactiveProperty();

        AbilityCursorIndex = battleCursorSystem.AbilityCursorIndex.ToReadOnlyReactiveProperty();
        EnemyTargetCursorIndex = battleCursorSystem.EnemyTargetCursorIndex.ToReadOnlyReactiveProperty();
        IsShowingAbilityDetail = battleCursorSystem.IsShowingAbilityDetail.ToReadOnlyReactiveProperty();
        IsInspectingStatus = battleCursorSystem.IsInspectingStatus.ToReadOnlyReactiveProperty();
    }

    public ReadOnlyReactiveProperty<List<AbilitySelectElement>> AbilitySelectElements { get; }
    public ReadOnlyReactiveProperty<List<TargetSelectElement>> EnemyTargetSelectElements { get; }

    public ReadOnlyReactiveProperty<int> AbilityCursorIndex { get; }
    public ReadOnlyReactiveProperty<int> EnemyTargetCursorIndex { get; }

    // アビリティの詳細説明(吹き出し)を表示すべき状態か
    public ReadOnlyReactiveProperty<bool> IsShowingAbilityDetail { get; }

    // バフ・デバフの確認画面を出している状態か(アビリティ一覧を右へ退けるのに使う)
    public ReadOnlyReactiveProperty<bool> IsInspectingStatus { get; }

    // 非表示演出で「選択されたアビリティ」を判定するために使う
    public AbilityDataAsset LastConfirmedAbility => _battleMenuManager.LastConfirmedAbility;

    // アビリティ一覧の非表示演出の開始/終了をViewから受け取り、BattleMenuManagerへ中継する
    public void NotifyAbilityMenuHidden(bool isHidden)
    {
        _battleMenuManager.NotifyAbilityMenuHidden(isHidden);
    }
}
