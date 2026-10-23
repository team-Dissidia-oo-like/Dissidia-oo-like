using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 生きている対象それぞれからバフを1つ奪い、自分に付与する(例: 1-スティールショット)。残りターンは元のまま(D-171)
[CreateAssetMenu(fileName = "BuffStealAbilityData", menuName = "Scriptable Objects/Ability/BuffStealAbilityDataAsset")]
public class BuffStealAbilityDataAsset : AbilityDataAsset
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
            // 撃った弾で倒れた相手からは奪わない(奪うのは2発撃った後。D-168)
            var target = characters.FirstOrDefault(c => c.Id == targetId);
            if (target == null || !target.IsAlive) continue;
            statusEffectManager.TryTransferOneBuff(targetId, userId);
        }
    }
}
