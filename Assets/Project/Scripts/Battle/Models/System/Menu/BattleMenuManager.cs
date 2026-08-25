using System.Collections.Generic;
using System.Linq;
using R3;

// 手番キャラのアビリティ選択・対象選択の状態を管理する。
//
// 「単体の敵ターゲット」はアビリティの種類によらず常に必要(将来の「敵を吹き飛ばす」等の追加効果向け)なため、
// アビリティ選択と敵ターゲット選択は同一画面上の2つのカーソル(BattleCursorSystem)で同時に行う(State A)。
// ただしSingleAllyだけは「どの味方を対象にするか」の選択が別途必要なため、
// State AでFire(確定)した後、SingleAllyの場合のみ味方選択(State B)に遷移する1段階だけの画面遷移を持つ。
public class BattleMenuManager
{
    CharacterStatus _actor;
    IReadOnlyList<CharacterStatus> _characters;

    AbilityDataAsset _pendingAbility;
    CharacterStatus _pendingEnemyTarget;

    readonly ReactiveProperty<List<AbilitySelectElement>> _abilitySelectElements = new(new List<AbilitySelectElement>());
    public ReadOnlyReactiveProperty<List<AbilitySelectElement>> AbilitySelectElements => _abilitySelectElements;

    readonly ReactiveProperty<List<TargetSelectElement>> _enemyTargetSelectElements = new(new List<TargetSelectElement>());
    public ReadOnlyReactiveProperty<List<TargetSelectElement>> EnemyTargetSelectElements => _enemyTargetSelectElements;

    readonly ReactiveProperty<List<TargetSelectElement>> _allyTargetSelectElements = new(new List<TargetSelectElement>());
    public ReadOnlyReactiveProperty<List<TargetSelectElement>> AllyTargetSelectElements => _allyTargetSelectElements;

    // true = State B(味方選択中)。falseの間はState A(アビリティ+敵ターゲット選択中)
    readonly ReactiveProperty<bool> _isSelectingAlly = new(false);
    public ReadOnlyReactiveProperty<bool> IsSelectingAlly => _isSelectingAlly;

    readonly Subject<BattleAbilitySelection> _onSelectionConfirmed = new();
    public Observable<BattleAbilitySelection> OnSelectionConfirmed => _onSelectionConfirmed;

    // 手番キャラのアビリティ選択を開始する(プレイヤー手番開始時に呼ばれる想定)
    public void StartSelection(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters)
    {
        _actor = actor;
        _characters = characters;
        _isSelectingAlly.Value = false;

        _abilitySelectElements.Value = actor.Abilities
            .Select((ability, index) => new AbilitySelectElement(ability, index))
            .ToList();

        _enemyTargetSelectElements.Value = _characters
            .Where(c => c.Team != _actor.Team && c.IsAlive)
            .Select((target, index) => new TargetSelectElement(target, index))
            .ToList();
    }

    // State AでFire時、その瞬間の両カーソル位置を渡して確定を試みる。
    // SingleAllyならState B(味方選択)へ遷移し、それ以外は候補が揃っていればその場で選択を確定する。
    public void Confirm(int abilityIndex, int enemyTargetIndex)
    {
        if (_isSelectingAlly.Value) return;

        var ability = _abilitySelectElements.CurrentValue.FirstOrDefault(e => e.Index == abilityIndex)?.Ability;
        if (ability == null) return;

        var enemyTarget = _enemyTargetSelectElements.CurrentValue.FirstOrDefault(e => e.Index == enemyTargetIndex)?.Target;
        if (enemyTarget == null) return;

        if (ability.Target == AbilityTarget.SingleAlly)
        {
            _pendingAbility = ability;
            _pendingEnemyTarget = enemyTarget;
            _allyTargetSelectElements.Value = _characters
                .Where(c => c.Team == _actor.Team && c.IsAlive)
                .Select((target, index) => new TargetSelectElement(target, index))
                .ToList();
            _isSelectingAlly.Value = true;
            return;
        }

        // Viewが「どのアビリティが選択されたか」をOnSelectionConfirmedから判定できるよう、一覧を空にする前に発火する
        _onSelectionConfirmed.OnNext(new BattleAbilitySelection(ability, enemyTarget, null));
        _abilitySelectElements.Value = new List<AbilitySelectElement>();
    }

    // State BでFire時、味方ターゲットカーソル位置を渡して選択を確定する
    public void ConfirmAlly(int allyTargetIndex)
    {
        if (!_isSelectingAlly.Value) return;

        var allyTarget = _allyTargetSelectElements.CurrentValue.FirstOrDefault(e => e.Index == allyTargetIndex)?.Target;
        if (allyTarget == null) return;

        // Viewが「どのアビリティが選択されたか」をOnSelectionConfirmedから判定できるよう、一覧を空にする前に発火する
        _onSelectionConfirmed.OnNext(new BattleAbilitySelection(_pendingAbility, _pendingEnemyTarget, allyTarget));
        _abilitySelectElements.Value = new List<AbilitySelectElement>();
        _isSelectingAlly.Value = false;
    }

    // State BでCancel時、味方選択をやめてState Aに戻る
    public void CancelAllySelect()
    {
        if (!_isSelectingAlly.Value) return;
        _isSelectingAlly.Value = false;
    }
}

public readonly struct BattleAbilitySelection
{
    public BattleAbilitySelection(AbilityDataAsset ability, CharacterStatus enemyTarget, CharacterStatus allyTarget)
    {
        Ability = ability;
        EnemyTarget = enemyTarget;
        AllyTarget = allyTarget;
    }

    public AbilityDataAsset Ability { get; }
    public CharacterStatus EnemyTarget { get; }
    public CharacterStatus AllyTarget { get; } // SingleAlly以外はnull
}
