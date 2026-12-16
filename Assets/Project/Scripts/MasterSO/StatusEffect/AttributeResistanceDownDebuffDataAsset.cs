using UnityEngine;

// 付与中、対象の指定属性の耐性を固定値だけ下げる(例: 火耐性ダウン)。耐性は0.5=ダメージ半減、負=弱点
[CreateAssetMenu(fileName = "AttributeResistanceDownDebuffData", menuName = "Scriptable Objects/StatusEffect/AttributeResistanceDownDebuffDataAsset")]
public class AttributeResistanceDownDebuffDataAsset : DebuffDataAsset
{
    public AttributeType Attribute = AttributeType.Fire; // 耐性を下げる属性
    public float Amount = 0.125f; // 下げる耐性の値

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.AddAttributeResistance(Attribute, -Amount);
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        // 付与されていなければエントリ自体が無いので、何も足さない
        if (!target.AttributeResistance.Exists(e => e.Type == Attribute)) return;
        target.AddAttributeResistance(Attribute, Amount);
    }
}
