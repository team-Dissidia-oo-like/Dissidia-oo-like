using System.Linq;
using UnityEngine;

// 生きている相手に、指定した属性の耐性が0以上のキャラがRequiredCount体以上いるときに成立する(例: オイル)
[CreateAssetMenu(fileName = "AttributeResistantOpponentCountCondition", menuName = "Scriptable Objects/Ability/ActivationCondition/AttributeResistantOpponentCountConditionDataAsset")]
public class AttributeResistantOpponentCountConditionDataAsset : AbilityActivationConditionDataAsset
{
    // 耐性を見る属性
    public AttributeType Attribute;
    // 成立に必要な体数(この数以上で成立)
    public int RequiredCount = 2;

    public override bool IsSatisfied(AbilityActivationContext context) =>
        context.AliveOpponents.Count(c => c.GetAttributeResistance(Attribute) >= 0f) >= RequiredCount;
}
