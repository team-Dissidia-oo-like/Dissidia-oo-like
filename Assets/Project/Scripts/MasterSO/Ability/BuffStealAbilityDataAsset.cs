using System.Collections.Generic;
using UnityEngine;

// 対象のバフを1つ奪い、自分に付与する(例: 1-スティールショット)
[CreateAssetMenu(fileName = "BuffStealAbilityData", menuName = "Scriptable Objects/Ability/BuffStealAbilityDataAsset")]
public class BuffStealAbilityDataAsset : AbilityDataAsset
{
    public override void ApplyAdditionalEffect(
        string userId,
        string targetId,
        StatusEffectManager statusEffectManager,
        TurnOrderCalculator turnOrderCalculator,
        IReadOnlyList<CharacterStatus> characters)
    {
        statusEffectManager.TryTransferOneBuff(targetId, userId);
    }
}
