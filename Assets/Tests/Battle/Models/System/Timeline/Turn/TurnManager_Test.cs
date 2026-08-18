using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class TurnManager_Test
{
    [Test]
    public void Constructor_PublishesInitialUpcomingTurns()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());

            Assert.AreEqual(TurnManager.DefaultPreviewCount, turnManager.UpcomingTurns.CurrentValue.Count);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    public void AdvanceTurn_ReturnsFastestCharacterAndRefreshesPreview()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());

            var actor = turnManager.AdvanceTurn();

            Assert.AreEqual(CharacterTeam.Player, actor.Team);
            Assert.AreEqual(TurnManager.DefaultPreviewCount, turnManager.UpcomingTurns.CurrentValue.Count);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    public void EndTurn_RaisesTurnEndedWithGivenActor()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            CharacterStatus notified = null;
            turnManager.TurnEnded += actor => notified = actor;

            var actedCharacter = battleMemberManager.Characters[0];
            turnManager.EndTurn(actedCharacter);

            Assert.AreEqual(actedCharacter, notified);
        }
        finally
        {
            cleanup();
        }
    }

    static (BattleMemberManager, Action cleanup) CreateBattleMemberManager()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 20f;

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        void Cleanup()
        {
            UnityEngine.Object.DestroyImmediate(player);
            UnityEngine.Object.DestroyImmediate(enemy);
        }

        return (battleMemberManager, Cleanup);
    }
}
