using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class MutuallyExclusiveDebuffDataAsset_Test
{
    // 競合デバフが付与されている状態で付与すると、競合デバフが取り除かれる(例: 濡鳥の怨念→青龍の威圧)
    [Test]
    public void TryApply_RemovesConflictingDebuff_WhenPresent()
    {
        var created = new List<Object>();
        var (manager, characterId) = CreateManagerWithCharacter(created);
        var conflicting = CreateDebuff("青龍の威圧", null, created);
        var debuff = CreateDebuff("濡鳥の怨念", conflicting, created);
        manager.TryApply(characterId, conflicting);

        manager.TryApply(characterId, debuff);

        var effects = manager.GetActiveEffects(characterId);
        Assert.AreEqual(1, effects.Count);
        Assert.AreEqual("濡鳥の怨念", effects[0].Name);

        DestroyAll(created);
    }

    // 競合デバフが付与されていない場合は、自身が通常通り付与されるだけで何も起きない
    [Test]
    public void TryApply_JustAppliesItself_WhenConflictingDebuffNotPresent()
    {
        var created = new List<Object>();
        var (manager, characterId) = CreateManagerWithCharacter(created);
        var conflicting = CreateDebuff("青龍の威圧", null, created);
        var debuff = CreateDebuff("濡鳥の怨念", conflicting, created);

        var result = manager.TryApply(characterId, debuff);

        Assert.IsTrue(result);
        Assert.AreEqual(1, manager.GetActiveEffects(characterId).Count);

        DestroyAll(created);
    }

    static MutuallyExclusiveDebuffDataAsset CreateDebuff(string name, DebuffDataAsset conflictingDebuff, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<MutuallyExclusiveDebuffDataAsset>();
        asset.Name = name;
        asset.Frame = EffectFrame.Silver;
        asset.ConflictingDebuff = conflictingDebuff;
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
        var characterId = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy).Id;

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
