using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class AbilityContext_Test
{
    [Test]
    public void Constructor_PartitionsCharactersBySelfAllyEnemy()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager) = CreateManagers(created);
        var self = new CharacterStatus("self", "Self", null, CharacterTeam.Player, 10f, 0f, 0f, 0);
        var ally = new CharacterStatus("ally", "Ally", null, CharacterTeam.Player, 10f, 0f, 0f, 0);
        var enemyA = new CharacterStatus("enemyA", "EnemyA", null, CharacterTeam.Enemy, 10f, 0f, 0f, 0);
        var enemyB = new CharacterStatus("enemyB", "EnemyB", null, CharacterTeam.Enemy, 10f, 0f, 0f, 0);
        var characters = new List<CharacterStatus> { self, ally, enemyA, enemyB };

        var context = new AbilityContext(self, characters, statusEffectManager, specialParameterManager);

        Assert.AreEqual(1, context.Allies.Count);
        Assert.AreEqual(2, context.Enemies.Count);

        DestroyAll(created);
    }

    [Test]
    public void GetSelfSpecialParameterValue_ReturnsRegisteredValue()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager) = CreateManagers(created);
        var self = new CharacterStatus("self", "Self", null, CharacterTeam.Player, 10f, 0f, 0f, 0);
        var characters = new List<CharacterStatus> { self };
        var voltage = CreateParameter("ボルテージ", 1, 10, created);
        specialParameterManager.Register(self.Id, voltage);
        specialParameterManager.Increment(self.Id, voltage, 4);

        var context = new AbilityContext(self, characters, statusEffectManager, specialParameterManager);

        Assert.AreEqual(5, context.GetSelfSpecialParameterValue(voltage));

        DestroyAll(created);
    }

    static SpecialParameterDataAsset CreateParameter(string name, int initialValue, int maxValue, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        asset.Name = name;
        asset.InitialValue = initialValue;
        asset.MaxValue = maxValue;
        created.Add(asset);
        return asset;
    }

    static (StatusEffectManager, SpecialParameterManager) CreateManagers(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Dummy";
        player.Speed = 10f;
        player.HP = 100;
        EnsureId(player);
        created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Dummy";
        enemy.Speed = 10f;
        enemy.HP = 100;
        EnsureId(enemy);
        created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();

        return (statusEffectManager, specialParameterManager);
    }

    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }
}
