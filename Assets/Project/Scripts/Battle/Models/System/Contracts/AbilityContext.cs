using System.Collections.Generic;
using System.Linq;

public interface IAbilityContext
{
    ICharacterBuffState Self { get; }
    IReadOnlyList<ICharacterBuffState> Allies { get; }
    IReadOnlyList<ICharacterBuffState> Enemies { get; }
    int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter);
    int GetSelfCurrentHp();

    // characterIdが今受けるダメージにかかる軽減の倍率(敵AIの予測用)。includeOneHitがfalseなら最初の1ヒットで解除される軽減を含めない。
    // 既定は軽減なし
    float GetDamageTakenMultiplier(string characterId, bool includeOneHit) => 1f;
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

// StatusEffectManager/SpecialParameterManagerが保持する状態から、アビリティ計算用のIAbilityContextを組み立てる
public class AbilityContext : IAbilityContext
{
    public AbilityContext(
        CharacterStatus self,
        IReadOnlyList<CharacterStatus> characters,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager)
    {
        _self = self;
        _specialParameterManager = specialParameterManager;
        _statusEffectManager = statusEffectManager;
        Self = statusEffectManager.GetBuffState(self.Id);
        Allies = characters
            .Where(c => c.Team == self.Team && c.Id != self.Id)
            .Select(c => statusEffectManager.GetBuffState(c.Id))
            .ToList();
        Enemies = characters
            .Where(c => c.Team != self.Team)
            .Select(c => statusEffectManager.GetBuffState(c.Id))
            .ToList();
    }

    readonly CharacterStatus _self;
    readonly SpecialParameterManager _specialParameterManager;
    readonly StatusEffectManager _statusEffectManager;

    public ICharacterBuffState Self { get; }
    public IReadOnlyList<ICharacterBuffState> Allies { get; }
    public IReadOnlyList<ICharacterBuffState> Enemies { get; }

    public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
        _specialParameterManager.GetValue(_self.Id, parameter);

    public int GetSelfCurrentHp() => _self.CurrentHp.CurrentValue;

    public float GetDamageTakenMultiplier(string characterId, bool includeOneHit) =>
        _statusEffectManager.GetDamageTakenMultiplier(characterId, includeOneHit);
}
