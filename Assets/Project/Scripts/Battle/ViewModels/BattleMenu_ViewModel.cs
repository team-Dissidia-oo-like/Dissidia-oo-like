using System.Collections.Generic;
using R3;

// BattleMenuManager/BattleCursorSystemの値をViewへそのまま中継する薄いViewModel。
// 敵ターゲットカーソルは敵オブジェクトのフィールド配置が無いと表示を実装できないためスコープ外。
// 味方ターゲット選択(SingleAlly)に対応するViewも今回未実装のため、いずれも公開しない。
public class BattleMenu_ViewModel
{
    public BattleMenu_ViewModel(BattleMenuManager battleMenuManager, BattleCursorSystem battleCursorSystem)
    {
        AbilitySelectElements = battleMenuManager.AbilitySelectElements.ToReadOnlyReactiveProperty();
        OnSelectionConfirmed = battleMenuManager.OnSelectionConfirmed;

        Focus = battleCursorSystem.Focus.ToReadOnlyReactiveProperty();
        AbilityCursorIndex = battleCursorSystem.AbilityCursorIndex.ToReadOnlyReactiveProperty();
    }

    public ReadOnlyReactiveProperty<List<AbilitySelectElement>> AbilitySelectElements { get; }
    public Observable<BattleAbilitySelection> OnSelectionConfirmed { get; }

    public ReadOnlyReactiveProperty<BattleMenuFocus> Focus { get; }
    public ReadOnlyReactiveProperty<int> AbilityCursorIndex { get; }
}
