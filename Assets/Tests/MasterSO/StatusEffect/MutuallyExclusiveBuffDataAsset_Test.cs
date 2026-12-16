using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class MutuallyExclusiveBuffDataAsset_Test
{
    // 競合バフが付与されている状態で付与すると、競合バフが取り除かれる(例: 濡烏の加護→青龍の加護)
    [Test]
    public void TryApply_RemovesConflictingBuff_WhenPresent()
    {
        var created = new List<Object>();
        var (manager, characterId) = CreateManagerWithCharacter(created);
        var conflicting = CreateBuff("青龍の加護", null, created);
        var buff = CreateBuff("濡烏の加護", conflicting, created);
        manager.TryApply(characterId, conflicting);

        manager.TryApply(characterId, buff);

        var effects = manager.GetActiveEffects(characterId);
        Assert.AreEqual(1, effects.Count);
        Assert.AreEqual("濡烏の加護", effects[0].Name);

        DestroyAll(created);
    }

    // 競合バフが付与されていない場合は、自身が通常通り付与されるだけで何も起きない
    [Test]
    public void TryApply_JustAppliesItself_WhenConflictingBuffNotPresent()
    {
        var created = new List<Object>();
        var (manager, characterId) = CreateManagerWithCharacter(created);
        var conflicting = CreateBuff("青龍の加護", null, created);
        var buff = CreateBuff("濡烏の加護", conflicting, created);

        var result = manager.TryApply(characterId, buff);

        Assert.IsTrue(result);
        Assert.AreEqual(1, manager.GetActiveEffects(characterId).Count);

        DestroyAll(created);
    }

    static MutuallyExclusiveBuffDataAsset CreateBuff(string name, BuffDataAsset conflictingBuff, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<MutuallyExclusiveBuffDataAsset>();
        asset.Name = name;
        asset.Frame = EffectFrame.Silver;
        asset.ConflictingBuff = conflictingBuff;
        created.Add(asset);
        return asset;
    }

    static (StatusEffectManager, string characterId) CreateManagerWithCharacter(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Speed = 10f;
        player.HP = 100;
        EnsureId(player);
        created.Add(player);
        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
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
        var manager = new StatusEffectManager(turnManager, battleMemberManager);
        var characterId = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player).Id;

        return (manager, characterId);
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
