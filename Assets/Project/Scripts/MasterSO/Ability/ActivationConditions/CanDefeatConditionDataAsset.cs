using System.Linq;
using UnityEngine;

// このアビリティで、生きている相手の誰か1体を倒せるときに成立する(例: とびつく)。
// 全ヒットの合計ダメージは実行時と同じ式・丸めで求め(D-155)、対象の被ダメージ軽減(1ヒットで解除される気合は最初の1ヒットだけ)を含めて現在HPと比べる(D-196)
[CreateAssetMenu(fileName = "CanDefeatCondition", menuName = "Scriptable Objects/Ability/ActivationCondition/CanDefeatConditionDataAsset")]
public class CanDefeatConditionDataAsset : AbilityActivationConditionDataAsset
{
    public override bool IsSatisfied(AbilityActivationContext context)
    {
        return context.AliveOpponents.Any(target =>
            AbilityExecutor.PredictTotalDamage(context.Ability, context.Actor, target, context.AbilityContext) >= target.CurrentHp.CurrentValue);
    }
}
