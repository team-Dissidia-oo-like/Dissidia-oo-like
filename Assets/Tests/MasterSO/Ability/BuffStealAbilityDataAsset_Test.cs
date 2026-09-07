using System.Collections.Generic;
using UnityEngine;
using NUnit.Framework;

public class BuffStealAbilityDataAsset_Test
{
    [Test]
    public void ApplyAdditionalEffect_MovesOneBuffFromTargetToUser()
    {
        var created = new List<Object>();
        var (turnManager, battleMemberManager) = CreateTurnManager(created);
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = "加速";
        buff.Frame = EffectFrame.Silver;
        created.Add(buff);
        statusEffectManager.TryApply("target", buff);
        var ability = ScriptableObject.CreateInstance<BuffStealAbilityDataAsset>();
        created.Add(ability);

        ability.ApplyAdditionalEffect("user", "target", statusEffectManager, new TurnOrderCalculator(), new List<CharacterStatus>());

        Assert.AreEqual(0, statusEffectManager.GetActiveEffects("target").Count);
        Assert.AreEqual(1, statusEffectManager.GetActiveEffects("user").Count);

        DestroyAll(created);
    }

    static (TurnManager, BattleMemberManager) CreateTurnManager(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Speed = 10f;
        player.HP = 100;
        created.Add(player);
        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Speed = 10f;
        enemy.HP = 100;
        created.Add(enemy);
        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        return (new TurnManager(battleMemberManager, new TurnOrderCalculator()), battleMemberManager);
    }

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }
}
