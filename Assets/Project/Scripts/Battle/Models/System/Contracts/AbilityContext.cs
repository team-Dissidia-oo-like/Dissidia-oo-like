using System.Collections.Generic;

public interface IAbilityContext
{
    ICharacterBuffState Self { get; }
    IReadOnlyList<ICharacterBuffState> Allies { get; }
    IReadOnlyList<ICharacterBuffState> Enemies { get; }
}

public interface ICharacterBuffState
{
    bool HasBuff(string buffId);
    bool HasDebuff(string debuffId);
    int BuffCount { get; }
    int DebuffCount { get; }
    int CountBuffsByCategory(BuffCategory category);
    int CountDebuffsByCategory(DebuffCategory category);
}
