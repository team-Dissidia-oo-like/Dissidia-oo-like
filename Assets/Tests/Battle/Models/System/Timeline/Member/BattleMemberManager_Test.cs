using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class BattleMemberManager_Test
{
    [Test]
    public void Characters_ContainsPlayersAndEnemiesWithSpeed()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 15f;

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 8f;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.AreEqual(2, battleMemberManager.Characters.Count);
        Assert.IsTrue(battleMemberManager.Characters.Any(c => c.Team == CharacterTeam.Player && c.Name == "Player" && c.Speed == 15f));
        Assert.IsTrue(battleMemberManager.Characters.Any(c => c.Team == CharacterTeam.Enemy && c.Name == "Enemy" && c.Speed == 8f));

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // CharacterDataAssetの属性耐性・攻撃属性耐性がCharacterStatusにそのまま引き継がれる
    [Test]
    public void Characters_CarryOverResistancesFromCharacterDataAsset()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.3f } };
        player.AttackTypeResistance = new List<AttackTypeResistanceEntry> { new() { Type = AttackType.Melee, Value = 0.1f } };

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        Assert.AreEqual(0.3f, playerStatus.GetAttributeResistance(AttributeType.Fire));
        Assert.AreEqual(0.1f, playerStatus.GetAttackTypeResistance(AttackType.Melee));

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }
}
