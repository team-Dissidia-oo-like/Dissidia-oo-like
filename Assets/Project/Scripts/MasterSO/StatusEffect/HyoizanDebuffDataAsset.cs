using UnityEngine;

// サムライのEX-憑依斬が相手に付けるデバフ(濡鳥の怨念・青龍の威圧)。相互排他に加えて、付与中、
// 対象の与ダメージを減らし、被ダメージを増やし、指定属性の耐性を下げる(D-246)。耐性の書き込みはCharacterStatus.AddAttributeResistance
[CreateAssetMenu(fileName = "HyoizanDebuffData", menuName = "Scriptable Objects/StatusEffect/HyoizanDebuffDataAsset")]
public class HyoizanDebuffDataAsset : MutuallyExclusiveDebuffDataAsset
{
    public float DamageDealtDownRate = 0.03f;                   // 対象の与ダメージを減らす割合(0.03=3%減)
    public float DamageTakenUpRate;                             // 対象の被ダメージを増やす割合(0.02=2%増)。0なら増やさない
    public AttributeType ResistanceDownAttribute = AttributeType.Water; // 耐性を下げる属性
    public float ResistanceDownAmount = 0.125f;                 // 下げる耐性の値(正の値。「耐性を1下げる」の1は0.125。D-247)

    public override float DamageDealtMultiplier => 1f - DamageDealtDownRate;

    public override float DamageTakenMultiplier => 1f + DamageTakenUpRate;

    // 先に基底で競合デバフを消してから(消される側の解除で、その耐性は戻る)、自分の耐性を下げる
    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        base.OnApplied(target, statusEffectManager);
        if (target == null) return;
        target.AddAttributeResistance(ResistanceDownAttribute, -ResistanceDownAmount);
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.AddAttributeResistance(ResistanceDownAttribute, ResistanceDownAmount);
    }
}
