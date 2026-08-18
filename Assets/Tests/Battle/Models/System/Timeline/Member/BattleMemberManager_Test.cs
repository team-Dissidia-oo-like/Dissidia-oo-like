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
}
