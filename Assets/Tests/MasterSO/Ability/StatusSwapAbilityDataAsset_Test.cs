using System.Collections.Generic;
using UnityEngine;
using NUnit.Framework;

public class StatusSwapAbilityDataAsset_Test
{
    [Test]
    public void ApplyAdditionalEffect_SwapsAllBuffsAndDebuffs()
    {
        var created = new List<Object>();
        var (turnManager, battleMemberManager) = CreateTurnManager(created);
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);

        var targetBuff = ScriptableObject.CreateInstance<BuffDataAsset>();
        targetBuff.Name = "加速";
        targetBuff.Frame = EffectFrame.Silver;
        created.Add(targetBuff);
        statusEffectManager.TryApply("target", targetBuff);

        var userDebuff = ScriptableObject.CreateInstance<DebuffDataAsset>();
        userDebuff.Name = "攻撃力ダウン";
        userDebuff.Frame = EffectFrame.None;
        created.Add(userDebuff);
        statusEffectManager.TryApply("user", userDebuff);

        var ability = ScriptableObject.CreateInstance<StatusSwapAbilityDataAsset>();
        created.Add(ability);

        ability.ApplyAdditionalEffect("user", "target", statusEffectManager, new TurnOrderCalculator(), new List<CharacterStatus>());

        // targetの加速(バフ)はuserへ、userの攻撃力ダウン(デバフ)はtargetへ、それぞれ移っている
        Assert.AreEqual(1, statusEffectManager.GetActiveEffects("user").Count);
        Assert.IsTrue(statusEffectManager.GetActiveEffects("user")[0].Asset is BuffDataAsset);
        Assert.AreEqual(1, statusEffectManager.GetActiveEffects("target").Count);
        Assert.IsTrue(statusEffectManager.GetActiveEffects("target")[0].Asset is DebuffDataAsset);

        DestroyAll(created);
    }

    [Test]
    public void ApplyAdditionalEffect_PutsUsersDebuffOnTarget()
    {
        var created = new List<Object>();
        var (turnManager, battleMemberManager) = CreateTurnManager(created);
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);

        var userDebuff = ScriptableObject.CreateInstance<DebuffDataAsset>();
        userDebuff.Name = "攻撃力ダウン";
        userDebuff.Frame = EffectFrame.None;
        created.Add(userDebuff);
        statusEffectManager.TryApply("user", userDebuff);

        var ability = ScriptableObject.CreateInstance<StatusSwapAbilityDataAsset>();
        created.Add(ability);

        ability.ApplyAdditionalEffect("user", "target", statusEffectManager, new TurnOrderCalculator(), new List<CharacterStatus>());

        Assert.AreEqual(0, statusEffectManager.GetActiveEffects("user").Count);
        Assert.AreEqual(1, statusEffectManager.GetActiveEffects("target").Count);
        Assert.IsTrue(statusEffectManager.GetActiveEffects("target")[0].Asset is DebuffDataAsset);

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
