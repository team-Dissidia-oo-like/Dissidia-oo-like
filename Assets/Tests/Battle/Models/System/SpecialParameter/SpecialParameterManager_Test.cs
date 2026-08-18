using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class SpecialParameterManager_Test
{
    [Test]
    public void GetValue_WithoutRegister_ReturnsInitialValue()
    {
        var created = new List<Object>();
        var (manager, _, player, _) = CreateManagerWithCharacters(created);
        var voltage = CreateParameter("ボルテージ", 1, 10, created);

        Assert.AreEqual(1, manager.GetValue(player.Id, voltage));

        DestroyAll(created);
    }

    [Test]
    public void Register_ThenGetValue_ReturnsInitialValue()
    {
        var created = new List<Object>();
        var (manager, _, player, _) = CreateManagerWithCharacters(created);
        var voltage = CreateParameter("ボルテージ", 1, 10, created);

        manager.Register(player.Id, voltage);

        Assert.AreEqual(1, manager.GetValue(player.Id, voltage));

        DestroyAll(created);
    }

    [Test]
    public void TurnEnded_IncrementsValue_ForRegisteredCharacterOnly()
    {
        var created = new List<Object>();
        var (manager, turnManager, player, enemy) = CreateManagerWithCharacters(created);
        var voltage = CreateParameter("ボルテージ", 1, 10, created);
        manager.Register(player.Id, voltage);

        turnManager.EndTurn(player);
        turnManager.EndTurn(enemy);

        Assert.AreEqual(2, manager.GetValue(player.Id, voltage));
        Assert.AreEqual(1, manager.GetValue(enemy.Id, voltage));

        DestroyAll(created);
    }

    [Test]
    public void TurnEnded_DoesNotExceedMaxValue()
    {
        var created = new List<Object>();
        var (manager, turnManager, player, _) = CreateManagerWithCharacters(created);
        var voltage = CreateParameter("ボルテージ", 9, 10, created);
        manager.Register(player.Id, voltage);

        turnManager.EndTurn(player);
        turnManager.EndTurn(player);

        Assert.AreEqual(10, manager.GetValue(player.Id, voltage));

        DestroyAll(created);
    }

    [Test]
    public void ResetAll_RestoresInitialValue()
    {
        var created = new List<Object>();
        var (manager, turnManager, player, _) = CreateManagerWithCharacters(created);
        var voltage = CreateParameter("ボルテージ", 1, 10, created);
        manager.Register(player.Id, voltage);
        turnManager.EndTurn(player);
        turnManager.EndTurn(player);

        manager.ResetAll(player.Id);

        Assert.AreEqual(1, manager.GetValue(player.Id, voltage));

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

    static (SpecialParameterManager manager, TurnManager turnManager, CharacterStatus player, CharacterStatus enemy) CreateManagerWithCharacters(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 10f;
        EnsureId(player);
        created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;
        EnsureId(enemy);
        created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new SpecialParameterManager(turnManager);

        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        return (manager, turnManager, playerStatus, enemyStatus);
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとDictionaryのキーに使えない(nullになる)ため、明示的に呼び出す。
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
