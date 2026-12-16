using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 生きている対象それぞれについて、設定した確率で行動順を1つ遅延する(例: 超音波)。
// 判定は対象ごとに乱数を1回ずつ、targetIdsの順に引く。倒れた対象と、charactersに居ないIDには引かず、遅延もしない
[CreateAssetMenu(fileName = "ProbabilisticDelayAbilityData", menuName = "Scriptable Objects/Ability/ProbabilisticDelayAbilityDataAsset")]
public class ProbabilisticDelayAbilityDataAsset : AbilityDataAsset
{
    [Range(0f, 1f)] public float Probability = 0.5f; // 対象ごとに遅延する確率。0なら遅延せず、1なら必ず遅延する

    public override void ApplyAdditionalEffect(
        string userId,
        IReadOnlyList<string> targetIds,
        StatusEffectManager statusEffectManager,
        TurnOrderCalculator turnOrderCalculator,
        IReadOnlyList<CharacterStatus> characters,
        IRandomSource random)
    {
        foreach (var targetId in targetIds)
        {
            // 撃った弾で倒れた相手は遅延しない(追加効果はヒットの後に発動する。D-168)
            var target = characters.FirstOrDefault(c => c.Id == targetId);
            if (target == null || !target.IsAlive) continue;
            // NextDoubleは1未満なので、Probability=1なら必ず遅延し、0なら一度も遅延しない
            if (random.NextDouble() < Probability)
            {
                turnOrderCalculator.Delay(target, characters);
            }
        }
    }
}
