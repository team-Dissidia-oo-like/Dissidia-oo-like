using System.Collections.Generic;
using R3;

// BattleMenuManager/BattleCursorSystemの値をViewへそのまま中継する薄いViewModel。
// 敵ターゲットカーソルは敵オブジェクトのフィールド配置が無いと表示を実装できないためスコープ外。
// 味方ターゲット選択(SingleAlly)に対応するViewも今回未実装のため、いずれも公開しない。
public class BattleMenu_ViewModel
{
    readonly BattleMenuManager _battleMenuManager;

    public BattleMenu_ViewModel(BattleMenuManager battleMenuManager, BattleCursorSystem battleCursorSystem)
    {
        _battleMenuManager = battleMenuManager;

        AbilitySelectElements = battleMenuManager.AbilitySelectElements.ToReadOnlyReactiveProperty();

        Focus = battleCursorSystem.Focus.ToReadOnlyReactiveProperty();
        AbilityCursorIndex = battleCursorSystem.AbilityCursorIndex.ToReadOnlyReactiveProperty();
    }

    public ReadOnlyReactiveProperty<List<AbilitySelectElement>> AbilitySelectElements { get; }

    public ReadOnlyReactiveProperty<BattleMenuFocus> Focus { get; }
    public ReadOnlyReactiveProperty<int> AbilityCursorIndex { get; }

    // 非表示演出で「選択されたアビリティ」を判定するために使う
    public AbilityDataAsset LastConfirmedAbility => _battleMenuManager.LastConfirmedAbility;

    // アビリティ一覧の非表示演出の開始/終了をViewから受け取り、BattleMenuManagerへ中継する
    public void NotifyAbilityMenuHidden(bool isHidden)
    {
        _battleMenuManager.NotifyAbilityMenuHidden(isHidden);
    }
}
