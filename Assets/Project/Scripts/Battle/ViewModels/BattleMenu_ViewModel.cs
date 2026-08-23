using System.Collections.Generic;
using R3;

// BattleMenuManager/BattleCursorSystemの値をViewへそのまま中継する薄いViewModel。
// 味方ターゲット選択(SingleAlly)に対応するViewは今回未実装のため、AllyTargetSelectElements/IsSelectingAllyは公開しない。
public class BattleMenu_ViewModel
{
    public BattleMenu_ViewModel(BattleMenuManager battleMenuManager, BattleCursorSystem battleCursorSystem)
    {
        AbilitySelectElements = battleMenuManager.AbilitySelectElements.ToReadOnlyReactiveProperty();
        EnemyTargetSelectElements = battleMenuManager.EnemyTargetSelectElements.ToReadOnlyReactiveProperty();

        Focus = battleCursorSystem.Focus.ToReadOnlyReactiveProperty();
        AbilityCursorIndex = battleCursorSystem.AbilityCursorIndex.ToReadOnlyReactiveProperty();
        EnemyTargetCursorIndex = battleCursorSystem.EnemyTargetCursorIndex.ToReadOnlyReactiveProperty();
    }

    public ReadOnlyReactiveProperty<List<AbilitySelectElement>> AbilitySelectElements { get; }
    public ReadOnlyReactiveProperty<List<TargetSelectElement>> EnemyTargetSelectElements { get; }

    public ReadOnlyReactiveProperty<BattleMenuFocus> Focus { get; }
    public ReadOnlyReactiveProperty<int> AbilityCursorIndex { get; }
    public ReadOnlyReactiveProperty<int> EnemyTargetCursorIndex { get; }
}
