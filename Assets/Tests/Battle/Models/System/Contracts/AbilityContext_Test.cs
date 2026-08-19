using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class AbilityContext_Test
{
    [Test]
    public void Constructor_PartitionsCharactersBySelfAllyEnemy()
    {
        var created = new List<Object>();
        var statusEffectManager = CreateStatusEffectManager(created);
        var self = new CharacterStatus("self", "Self", null, CharacterTeam.Player, 10f, 0f, 0f);
        var ally = new CharacterStatus("ally", "Ally", null, CharacterTeam.Player, 10f, 0f, 0f);
        var enemyA = new CharacterStatus("enemyA", "EnemyA", null, CharacterTeam.Enemy, 10f, 0f, 0f);
        var enemyB = new CharacterStatus("enemyB", "EnemyB", null, CharacterTeam.Enemy, 10f, 0f, 0f);
        var characters = new List<CharacterStatus> { self, ally, enemyA, enemyB };

        var context = new AbilityContext(self, characters, statusEffectManager);

        Assert.AreEqual(1, context.Allies.Count);
        Assert.AreEqual(2, context.Enemies.Count);

        DestroyAll(created);
    }

    [Test]
    public void Constructor_SelfReflectsStatusEffectManagerState()
    {
        var created = new List<Object>();
        var statusEffectManager = CreateStatusEffectManager(created);
        var self = new CharacterStatus("self", "Self", null, CharacterTeam.Player, 10f, 0f, 0f);
        var characters = new List<CharacterStatus> { self };
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = "加速";
        buff.Frame = EffectFrame.Silver;
        created.Add(buff);
        statusEffectManager.TryApply(self.Id, buff);

        var context = new AbilityContext(self, characters, statusEffectManager);

        Assert.AreEqual(1, context.Self.BuffCount);

        DestroyAll(created);
    }

    // StatusEffectManagerはTurnManagerのTurnEndedイベントを購読するためのみに必要とするので、
    // 中身のキャラクターはこのテストのSelf/Allies/Enemiesとは無関係な最小構成でよい。
    static StatusEffectManager CreateStatusEffectManager(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Dummy";
        player.Speed = 10f;
        created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Dummy";
        enemy.Speed = 10f;
        created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        return new StatusEffectManager(turnManager);
    }

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }
}
