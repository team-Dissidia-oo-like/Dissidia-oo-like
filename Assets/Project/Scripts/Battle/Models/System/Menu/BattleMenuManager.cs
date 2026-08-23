using System.Collections.Generic;
using System.Linq;
using R3;

// 手番キャラのアビリティ選択・対象選択の状態を管理する。
// アビリティ選択と対象選択は同一画面上の2つのカーソル(BattleCursorSystem)で同時に行うため、
// Edit側のような画面遷移(MenuType切り替え・Backスタック)は持たない。
public class BattleMenuManager
{
    CharacterStatus _actor;
    IReadOnlyList<CharacterStatus> _characters;

    readonly ReactiveProperty<List<AbilitySelectElement>> _abilitySelectElements = new(new List<AbilitySelectElement>());
    public ReadOnlyReactiveProperty<List<AbilitySelectElement>> AbilitySelectElements => _abilitySelectElements;

    readonly ReactiveProperty<List<TargetSelectElement>> _targetSelectElements = new(new List<TargetSelectElement>());
    public ReadOnlyReactiveProperty<List<TargetSelectElement>> TargetSelectElements => _targetSelectElements;

    readonly Subject<BattleAbilitySelection> _onSelectionConfirmed = new();
    public Observable<BattleAbilitySelection> OnSelectionConfirmed => _onSelectionConfirmed;

    // 手番キャラのアビリティ選択を開始する(プレイヤー手番開始時に呼ばれる想定)
    public void StartSelection(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters)
    {
        _actor = actor;
        _characters = characters;

        _abilitySelectElements.Value = actor.Abilities
            .Select((ability, index) => new AbilitySelectElement(ability, index))
            .ToList();

        OnAbilityHighlighted(0);
    }

    // アビリティカーソルが移動するたびにBattleCursorSystemから呼ばれ、対象候補を作り直す
    public void OnAbilityHighlighted(int abilityIndex)
    {
        var ability = _abilitySelectElements.CurrentValue.FirstOrDefault(e => e.Index == abilityIndex)?.Ability;

        IEnumerable<CharacterStatus> candidates = ability?.Target switch
        {
            AbilityTarget.SingleAlly => _characters.Where(c => c.Team == _actor.Team && c.IsAlive),
            AbilityTarget.Single => _characters.Where(c => c.Team != _actor.Team && c.IsAlive),
            _ => Enumerable.Empty<CharacterStatus>(),
        };

        _targetSelectElements.Value = candidates
            .Select((target, index) => new TargetSelectElement(target, index))
            .ToList();
    }

    // Fire時、その瞬間の両カーソル位置を渡して確定する。対象必須のアビリティで対象が未確定なら何もしない。
    public void Confirm(int abilityIndex, int targetIndex)
    {
        var ability = _abilitySelectElements.CurrentValue.FirstOrDefault(e => e.Index == abilityIndex)?.Ability;
        if (ability == null) return;

        CharacterStatus target = null;
        if (ability.Target == AbilityTarget.Single || ability.Target == AbilityTarget.SingleAlly)
        {
            target = _targetSelectElements.CurrentValue.FirstOrDefault(e => e.Index == targetIndex)?.Target;
            if (target == null) return;
        }

        _onSelectionConfirmed.OnNext(new BattleAbilitySelection(ability, target));
    }
}

public readonly struct BattleAbilitySelection
{
    public BattleAbilitySelection(AbilityDataAsset ability, CharacterStatus target)
    {
        Ability = ability;
        Target = target;
    }

    public AbilityDataAsset Ability { get; }
    public CharacterStatus Target { get; } // All/AllAllyの場合はnull
}
