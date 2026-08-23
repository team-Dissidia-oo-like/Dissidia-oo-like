using System;
using System.Collections.Generic;
using R3;

// アビリティカーソル・対象カーソルの2つを同時に保持する。
// Left/Rightでどちらを操作するか(Focus)を切り替え、Up/DownはFocus中のリストのカーソルを動かす。
// Fireは両カーソルの現在地をまとめてBattleMenuManager.Confirmに渡す。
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
        battleMenuManager.TargetSelectElements.Subscribe(elements =>
        {
            _targetMaxIndex = elements.Count - 1;
            _targetCursorIndex.Value = 0;
        });

        battleInput.MoveValue.Subscribe(OnMove);
        battleInput.OnFireEvent.Subscribe(_ => battleMenuManager.Confirm(_abilityCursorIndex.Value, _targetCursorIndex.Value));
    }

    readonly BattleMenuManager _battleMenuManager;

    readonly ReactiveProperty<BattleMenuFocus> _focus = new(BattleMenuFocus.Ability);
    public ReadOnlyReactiveProperty<BattleMenuFocus> Focus => _focus;

    readonly ReactiveProperty<int> _abilityCursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> AbilityCursorIndex => _abilityCursorIndex;

    readonly ReactiveProperty<int> _targetCursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> TargetCursorIndex => _targetCursorIndex;

    int _abilityMaxIndex = -1;
    int _targetMaxIndex = -1;

    void OnMove(Dictionary<Vector, bool> moveVector)
    {
        if (moveVector[Vector.Left] || moveVector[Vector.Right])
        {
            _focus.Value = _focus.Value == BattleMenuFocus.Ability ? BattleMenuFocus.Target : BattleMenuFocus.Ability;
            return;
        }

        int i = 0;
        if (moveVector[Vector.Up]) i--;
        else if (moveVector[Vector.Down]) i++;
        else return;

        if (_focus.Value == BattleMenuFocus.Ability)
        {
            if (_abilityMaxIndex < 0) return;
            var newIndex = Math.Clamp(_abilityCursorIndex.Value + i, 0, _abilityMaxIndex);
            if (newIndex == _abilityCursorIndex.Value) return;

            _abilityCursorIndex.Value = newIndex;
            _battleMenuManager.OnAbilityHighlighted(newIndex);
        }
        else
        {
            if (_targetMaxIndex < 0) return;
            _targetCursorIndex.Value = Math.Clamp(_targetCursorIndex.Value + i, 0, _targetMaxIndex);
        }
    }
}

public enum BattleMenuFocus
{
    Ability,
    Target,
}
