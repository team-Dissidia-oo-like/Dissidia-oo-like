using System.Collections.Generic;
using System.Linq;

public class CharacterBuffState : ICharacterBuffState
{
    public CharacterBuffState(IReadOnlyList<ActiveStatusEffect> activeEffects)
    {
        _activeEffects = activeEffects;
    }

    readonly IReadOnlyList<ActiveStatusEffect> _activeEffects;

    public bool HasBuff(string buffId) => _activeEffects.Any(e => e.Asset is BuffDataAsset && e.Asset.Id == buffId);
    public bool HasDebuff(string debuffId) => _activeEffects.Any(e => e.Asset is DebuffDataAsset && e.Asset.Id == debuffId);

    public int BuffCount => _activeEffects.Count(e => e.Asset is BuffDataAsset);
    public int DebuffCount => _activeEffects.Count(e => e.Asset is DebuffDataAsset);

    public int CountBuffsByCategory(BuffCategory category) =>
        _activeEffects.Count(e => e.Asset is BuffDataAsset buff && buff.Category == category);

    public int CountDebuffsByCategory(DebuffCategory category) =>
        _activeEffects.Count(e => e.Asset is DebuffDataAsset debuff && debuff.Category == category);
}
