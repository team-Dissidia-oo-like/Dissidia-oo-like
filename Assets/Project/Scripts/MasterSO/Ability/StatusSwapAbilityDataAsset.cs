using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 敵全体(対象)のバフを味方全体へ、味方全体のデバフを敵全体へ入れ替える(例: EX-ミラージュスワップ。D-170)。
// 味方は使用者と同じチームのキャラ(使用者を含む)。戦闘不能のキャラの除外と配り方はStatusEffectManager.ExchangeTeamEffectsが持つ
[CreateAssetMenu(fileName = "StatusSwapAbilityData", menuName = "Scriptable Objects/Ability/StatusSwapAbilityDataAsset")]
public class StatusSwapAbilityDataAsset : AbilityDataAsset
{
    public override void ApplyAdditionalEffect(
        string userId,
        IReadOnlyList<string> targetIds,
        StatusEffectManager statusEffectManager,
        TurnOrderCalculator turnOrderCalculator,
        IReadOnlyList<CharacterStatus> characters,
        IRandomSource random)
    {
        var user = characters.FirstOrDefault(c => c.Id == userId);
        if (user == null) return;
        var allyIds = characters.Where(c => c.Team == user.Team && c.IsAlive).Select(c => c.Id).ToList();
        var enemyIds = targetIds.Where(id => characters.FirstOrDefault(c => c.Id == id)?.IsAlive == true).ToList();
        statusEffectManager.ExchangeTeamEffects(allyIds, enemyIds);
    }
}
