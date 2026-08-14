using System;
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
    int CountBuffsByCategory(BuffCategory category);
}

// カテゴリ値はバフ・デバフ実装チケットで拡充する想定の骨組み
[Flags]
public enum BuffCategory
{
    None = 0,
    AttackUp = 1 << 0,
    DefenseUp = 1 << 1,
    SpeedUp = 1 << 2,
    AttackDown = 1 << 3,
    DefenseDown = 1 << 4,
    SpeedDown = 1 << 5,
}
