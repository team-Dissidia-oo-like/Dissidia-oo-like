using UnityEngine;

// 付与中、対象の守備力と全属性の耐性を固定値だけ上げ、新しいデバフを受け付けない(聖なる護り)。付与済みのデバフは消えない(D-199・D-200)。
// 「全属性」は無属性を除く7属性。耐性の書き込みはCharacterStatus.AddAttributeResistance(D-195)
[CreateAssetMenu(fileName = "HolyProtectionBuffData", menuName = "Scriptable Objects/StatusEffect/HolyProtectionBuffDataAsset")]
public class HolyProtectionBuffDataAsset : BuffDataAsset
{
    public float DefenseBonus = 20f;      // 上げる守備力
    public float ResistanceBonus = 0.1f;  // 無属性を除く各属性の耐性を上げる値

    static readonly AttributeType[] ProtectedAttributes =
    {
        AttributeType.Fire, AttributeType.Water, AttributeType.Thunder, AttributeType.Wind,
        AttributeType.Earth, AttributeType.Light, AttributeType.Dark,
    };

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Defense += DefenseBonus;
        foreach (var attribute in ProtectedAttributes)
        {
            target.AddAttributeResistance(attribute, ResistanceBonus);
        }
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Defense -= DefenseBonus;
        foreach (var attribute in ProtectedAttributes)
        {
            target.AddAttributeResistance(attribute, -ResistanceBonus);
        }
    }

    // デバフなら付与を断る。バフは通常どおり付く
    public override bool PreventsApplicationOf(StatusEffectDataAsset incoming) => incoming is DebuffDataAsset;
}
