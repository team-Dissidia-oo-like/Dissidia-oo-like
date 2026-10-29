using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 対象それぞれのバフを1つ消し、行動順を1つ遅延する(例: 2-ホワイトレーザー)
[CreateAssetMenu(fileName = "BuffDispelAndDelayAbilityData", menuName = "Scriptable Objects/Ability/BuffDispelAndDelayAbilityDataAsset")]
public class BuffDispelAndDelayAbilityDataAsset : AbilityDataAsset
{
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
            statusEffectManager.TryRemoveOneBuff(targetId);

            var target = characters.FirstOrDefault(c => c.Id == targetId);
            if (target != null)
            {
                turnOrderCalculator.Delay(target, characters);
            }
        }
    }
}
