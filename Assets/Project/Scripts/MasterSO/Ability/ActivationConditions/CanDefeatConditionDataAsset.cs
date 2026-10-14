using System.Linq;
using UnityEngine;

// このアビリティで、生きている相手の誰か1体を倒せるときに成立する(例: とびつく)。
// 1発のダメージは実行時と同じ式・丸めで求め(D-155)、攻撃回数を掛けて現在HPと比べる
[CreateAssetMenu(fileName = "CanDefeatCondition", menuName = "Scriptable Objects/Ability/ActivationCondition/CanDefeatConditionDataAsset")]
public class CanDefeatConditionDataAsset : AbilityActivationConditionDataAsset
{
    public override bool IsSatisfied(AbilityActivationContext context)
    {
        var attackCount = context.Ability.CalculateAttackCount(context.AbilityContext);
        return context.AliveOpponents.Any(target =>
        {
            var damagePerHit = AbilityExecutor.PredictDamagePerHit(context.Ability, context.Actor, target, context.AbilityContext);
            return damagePerHit * attackCount >= target.CurrentHp.CurrentValue;
        });
    }
}
