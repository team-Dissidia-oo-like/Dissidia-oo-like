using System.Linq;
using UnityEngine;

// 生きている相手に、HPが最大HPのHpRatio以下のキャラが1体もいないときに成立する(例: オイル)。
// ちょうどHpRatioのときも「以下」に含む。相手がいなければ該当者がいないので成立する
[CreateAssetMenu(fileName = "LowHpOpponentAbsentCondition", menuName = "Scriptable Objects/Ability/ActivationCondition/LowHpOpponentAbsentConditionDataAsset")]
public class LowHpOpponentAbsentConditionDataAsset : AbilityActivationConditionDataAsset
{
    // 「HPが低い」とみなす最大HPに対する割合(0.5なら半分以下)
    public float HpRatio = 0.5f;

    public override bool IsSatisfied(AbilityActivationContext context) =>
        !context.AliveOpponents.Any(c => c.CurrentHp.CurrentValue <= c.MaxHp * HpRatio);
}
