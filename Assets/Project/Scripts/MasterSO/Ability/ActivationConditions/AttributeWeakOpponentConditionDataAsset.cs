using System.Linq;
using UnityEngine;

// 生きている相手に、指定した属性が弱点(耐性が0未満)のキャラが1体以上いるときに成立する(例: ブレス・ほのお)
[CreateAssetMenu(fileName = "AttributeWeakOpponentCondition", menuName = "Scriptable Objects/Ability/ActivationCondition/AttributeWeakOpponentConditionDataAsset")]
public class AttributeWeakOpponentConditionDataAsset : AbilityActivationConditionDataAsset
{
    // 弱点かどうかを見る属性
    public AttributeType Attribute;

    public override bool IsSatisfied(AbilityActivationContext context) =>
        context.AliveOpponents.Any(c => c.GetAttributeResistance(Attribute) < 0f);
}
