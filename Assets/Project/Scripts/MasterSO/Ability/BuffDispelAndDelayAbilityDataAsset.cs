using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 対象のバフを1つ消し、対象の行動順を1つ遅延する(例: 2-ホワイトレーザー)
[CreateAssetMenu(fileName = "BuffDispelAndDelayAbilityData", menuName = "Scriptable Objects/Ability/BuffDispelAndDelayAbilityDataAsset")]
public class BuffDispelAndDelayAbilityDataAsset : AbilityDataAsset
{
    public override void ApplyAdditionalEffect(
        string userId,
        string targetId,
        StatusEffectManager statusEffectManager,
        TurnOrderCalculator turnOrderCalculator,
        IReadOnlyList<CharacterStatus> characters)
    {
        statusEffectManager.TryRemoveOneBuff(targetId);

        var target = characters.FirstOrDefault(c => c.Id == targetId);
        if (target != null)
        {
            turnOrderCalculator.Delay(target, characters);
        }
    }
}
