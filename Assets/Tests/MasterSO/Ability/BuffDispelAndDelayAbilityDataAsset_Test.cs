using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using NUnit.Framework;

public class BuffDispelAndDelayAbilityDataAsset_Test
{
    [Test]
    public void ApplyAdditionalEffect_RemovesOneBuff_AndDelaysTarget()
    {
        var created = new List<Object>();
        var turnOrderCalculator = new TurnOrderCalculator();
        var (turnManager, battleMemberManager) = CreateTurnManager(turnOrderCalculator, created);
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);

        // 速度比が2倍だと同キャラが連続で2回行動する枠が生まれてしまうため、
        // 最初の2枠で異なるキャラが1回ずつ行動する速度比(15:10)を選んでいる
        var user = new CharacterStatus("user", "User", null, CharacterTeam.Player, 10f, 0f, 0f, 1);
        var target = new CharacterStatus("target", "Target", null, CharacterTeam.Enemy, 15f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { user, target };
        var before = turnOrderCalculator.Simulate(characters, 2);
        Assert.AreEqual(target, before[0].Actor);
        Assert.AreEqual(user, before[1].Actor);

        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = "加速";
        buff.Frame = EffectFrame.Silver;
        created.Add(buff);
        statusEffectManager.TryApply("target", buff);
        var ability = ScriptableObject.CreateInstance<BuffDispelAndDelayAbilityDataAsset>();
        created.Add(ability);

        ability.ApplyAdditionalEffect("user", "target", statusEffectManager, turnOrderCalculator, characters);

        Assert.AreEqual(0, statusEffectManager.GetActiveEffects("target").Count);
        var after = turnOrderCalculator.Simulate(characters, 2);
        Assert.AreEqual(user, after[0].Actor);
        Assert.AreEqual(target, after[1].Actor);

        DestroyAll(created);
    }

    static (TurnManager, BattleMemberManager) CreateTurnManager(TurnOrderCalculator turnOrderCalculator, List<Object> created)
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
        return (new TurnManager(battleMemberManager, turnOrderCalculator), battleMemberManager);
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
