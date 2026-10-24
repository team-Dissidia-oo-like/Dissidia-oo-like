using System;
using UnityEngine;

// 付与中、対象の守備力と全属性の耐性を固定値だけ上げ、新しいデバフを受け付けない(聖なる護り)。付与済みのデバフは消えない(D-199・D-200)。
// 「全属性」は無属性を除く7属性。耐性は属性ごとのエントリを加減算し、エントリが無ければ付与時に追加する(D-195)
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
            AddResistance(target, attribute, ResistanceBonus);
        }
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Defense -= DefenseBonus;
        foreach (var attribute in ProtectedAttributes)
        {
            AddResistance(target, attribute, -ResistanceBonus);
        }
    }

    // デバフなら付与を断る。バフは通常どおり付く
    public override bool PreventsApplicationOf(StatusEffectDataAsset incoming) => incoming is DebuffDataAsset;

    // 該当属性のエントリがあれば加算し、無ければ(耐性0扱い)deltaのエントリを新規追加する。
    // 0.1は2進数で割り切れず、足して引いても元の値に戻らないことがある(戻らないと耐性0が極小の負になり、弱点と判定される)ので、小数第4位で丸めて書く
    static void AddResistance(CharacterStatus target, AttributeType attribute, float delta)
    {
        var list = target.AttributeResistance;
        var index = list.FindIndex(e => e.Type == attribute);
        if (index < 0)
        {
            list.Add(new AttributeTypeResistanceEntry { Type = attribute, Value = Round(delta) });
            return;
        }
        var entry = list[index];
        entry.Value = Round(entry.Value + delta);
        list[index] = entry;
    }

    static float Round(double value) => (float)Math.Round(value, 4);
}
