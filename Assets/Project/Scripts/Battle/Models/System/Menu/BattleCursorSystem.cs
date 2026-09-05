using System;
using System.Collections.Generic;
using R3;

// State A(アビリティ+敵ターゲット選択中、通常はこちら): アビリティカーソル・敵ターゲットカーソルの2つを同時に保持する。
// Left/Rightでどちらを操作するか(Focus)を切り替え、Up/DownはFocus中のリストのカーソルを動かす。
// Q/Eは、Focusの状態に関係なく常に敵ターゲットカーソルを直接動かす追加ショートカット。
// Fireは両カーソルの現在地をまとめてBattleMenuManager.Confirmに渡す(SingleAllyの場合はState Bへ遷移する)。
//
// State B(味方ターゲット選択中、SingleAlly確定後のみ発生): 味方ターゲットカーソルのみが有効になる。
// Up/Downでカーソル移動、Fireで確定(ConfirmAlly)、CancelでState Aに戻る(CancelAllySelect)。
public class BattleCursorSystem
{
    public BattleCursorSystem(BattleInput battleInput, BattleMenuManager battleMenuManager)
    {
        _battleMenuManager = battleMenuManager;

        battleMenuManager.AbilitySelectElements.Subscribe(elements =>
        {
            _abilityMaxIndex = elements.Count - 1;
            _abilityCursorIndex.Value = 0;
        });
        battleMenuManager.EnemyTargetSelectElements.Subscribe(elements =>
        {
            _enemyTargetMaxIndex = elements.Count - 1;
            _enemyTargetCursorIndex.Value = 0;
        });
        battleMenuManager.AllyTargetSelectElements.Subscribe(elements =>
        {
            _allyTargetMaxIndex = elements.Count - 1;
            _allyTargetCursorIndex.Value = 0;
        });
        // State Bから戻った際、Focusを毎回Abilityから始める
        battleMenuManager.IsSelectingAlly.Subscribe(isSelectingAlly =>
        {
            if (!isSelectingAlly) _focus.Value = BattleMenuFocus.Ability;
        });

        battleInput.MoveValue.Subscribe(OnMove);
        battleInput.OnFireEvent.Subscribe(_ => OnFire());
        battleInput.OnCancelEvent.Subscribe(_ => battleMenuManager.CancelAllySelect());
        battleInput.OnEnemyTargetShortcutEvent.Subscribe(OnEnemyTargetShortcut);
    }

    readonly BattleMenuManager _battleMenuManager;

    readonly ReactiveProperty<BattleMenuFocus> _focus = new(BattleMenuFocus.Ability);
    public ReadOnlyReactiveProperty<BattleMenuFocus> Focus => _focus;

    readonly ReactiveProperty<int> _abilityCursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> AbilityCursorIndex => _abilityCursorIndex;

    readonly ReactiveProperty<int> _enemyTargetCursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> EnemyTargetCursorIndex => _enemyTargetCursorIndex;

    readonly ReactiveProperty<int> _allyTargetCursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> AllyTargetCursorIndex => _allyTargetCursorIndex;

    int _abilityMaxIndex = -1;
    int _enemyTargetMaxIndex = -1;
    int _allyTargetMaxIndex = -1;

    void OnMove(Dictionary<Vector, bool> moveVector)
    {
        int i = 0;
        if (moveVector[Vector.Up]) i = -1;
        else if (moveVector[Vector.Down]) i = 1;

        if (_battleMenuManager.IsSelectingAlly.CurrentValue)
        {
            if (i == 0) return;
            _allyTargetCursorIndex.Value = Clamp(_allyTargetCursorIndex.Value, i, _allyTargetMaxIndex);
            return;
        }

        if (moveVector[Vector.Left] || moveVector[Vector.Right])
        {
            _focus.Value = _focus.Value == BattleMenuFocus.Ability ? BattleMenuFocus.EnemyTarget : BattleMenuFocus.Ability;
            return;
        }

        if (i == 0) return;

        if (_focus.Value == BattleMenuFocus.Ability)
        {
            _abilityCursorIndex.Value = Clamp(_abilityCursorIndex.Value, i, _abilityMaxIndex);
        }
        else
        {
            _enemyTargetCursorIndex.Value = Clamp(_enemyTargetCursorIndex.Value, i, _enemyTargetMaxIndex);
        }
    }

    void OnFire()
    {
        if (_battleMenuManager.IsSelectingAlly.CurrentValue)
        {
            _battleMenuManager.ConfirmAlly(_allyTargetCursorIndex.Value);
        }
        else
        {
            _battleMenuManager.Confirm(_abilityCursorIndex.Value, _enemyTargetCursorIndex.Value);
        }
    }

    void OnEnemyTargetShortcut(int delta)
    {
        if (_battleMenuManager.IsSelectingAlly.CurrentValue) return;

        _enemyTargetCursorIndex.Value = Clamp(_enemyTargetCursorIndex.Value, delta, _enemyTargetMaxIndex);
    }

    static int Clamp(int current, int delta, int maxIndex) =>
        maxIndex < 0 ? current : Math.Clamp(current + delta, 0, maxIndex);
}

public enum BattleMenuFocus
{
    Ability,
    EnemyTarget,
}
