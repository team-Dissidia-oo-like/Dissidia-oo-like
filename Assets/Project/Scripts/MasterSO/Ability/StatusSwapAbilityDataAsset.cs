using System.Collections.Generic;
using UnityEngine;

// 対象のバフを全て自分のものにし、自分のデバフを全て対象に付与する(例: EX-ミラージュスワップ)
[CreateAssetMenu(fileName = "StatusSwapAbilityData", menuName = "Scriptable Objects/Ability/StatusSwapAbilityDataAsset")]
public class StatusSwapAbilityDataAsset : AbilityDataAsset
{
    public override void ApplyAdditionalEffect(
        string userId,
        string targetId,
        StatusEffectManager statusEffectManager,
        TurnOrderCalculator turnOrderCalculator,
        IReadOnlyList<CharacterStatus> characters)
    {
        statusEffectManager.TransferAllBuffs(targetId, userId);
        statusEffectManager.TransferAllDebuffs(userId, targetId);
    }
}
