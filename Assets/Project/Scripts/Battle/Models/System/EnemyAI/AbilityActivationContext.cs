using System.Collections.Generic;

// 発動条件(AbilityActivationConditionDataAsset)の判定材料。
// AliveOpponentsは行動者から見た相手側の生存者だけ(戦闘不能のキャラは数にも対象にも入れない)
public class AbilityActivationContext
{
    public AbilityActivationContext(
        CharacterStatus actor,
        AbilityDataAsset ability,
        IReadOnlyList<CharacterStatus> aliveOpponents,
        IAbilityContext abilityContext)
    {
        Actor = actor;
        Ability = ability;
        AliveOpponents = aliveOpponents;
        AbilityContext = abilityContext;
    }

    public CharacterStatus Actor { get; }
    // 判定中のアビリティ(「倒せる」のように、アビリティ自身の威力・攻撃回数を見る条件が使う)
    public AbilityDataAsset Ability { get; }
    public IReadOnlyList<CharacterStatus> AliveOpponents { get; }
    public IAbilityContext AbilityContext { get; }
}
