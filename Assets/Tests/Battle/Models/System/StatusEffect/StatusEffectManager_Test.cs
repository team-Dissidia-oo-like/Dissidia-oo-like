using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class StatusEffectManager_Test
{
    [Test]
    public void TryApply_AddsEffect_WhenUnderCapacity()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        var buff = CreateBuff("加速", 3, EffectFrame.Silver, created);

        var result = manager.TryApply("a", buff);

        Assert.IsTrue(result);
        Assert.AreEqual(1, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TryApply_OverwritesSameName_RegardlessOfFrame()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        manager.TryApply("a", CreateBuff("加速", 3, EffectFrame.Silver, created));

        var result = manager.TryApply("a", CreateBuff("加速", 5, EffectFrame.Silver, created));

        var effects = manager.GetActiveEffects("a");
        Assert.IsTrue(result);
        Assert.AreEqual(1, effects.Count);
        Assert.AreEqual(5, effects[0].RemainingTurns);

        DestroyAll(created);
    }

    [Test]
    public void TryApply_Full_NoNoneFrame_NewIsNone_Fails()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        FillWithSilverBuffs(manager, "a", 10, created);

        var result = manager.TryApply("a", CreateDebuff("攻撃力ダウン", 8, EffectFrame.None, created));

        Assert.IsFalse(result);
        Assert.AreEqual(10, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TryApply_Full_NoNoneFrame_NewIsSilver_Fails()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        FillWithSilverBuffs(manager, "a", 10, created);

        var result = manager.TryApply("a", CreateBuff("反撃の構え", 5, EffectFrame.Silver, created));

        Assert.IsFalse(result);
        Assert.AreEqual(10, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TryApply_Full_WithNoneFrame_NewOverwritesMostRecentNoneFrame()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        FillWithSilverBuffs(manager, "a", 8, created);
        manager.TryApply("a", CreateDebuff("攻撃力ダウン", 8, EffectFrame.None, created));
        manager.TryApply("a", CreateDebuff("守備力ダウン", 8, EffectFrame.None, created));

        var result = manager.TryApply("a", CreateDebuff("素早さダウン", 8, EffectFrame.None, created));

        var effects = manager.GetActiveEffects("a");
        Assert.IsTrue(result);
        Assert.AreEqual(10, effects.Count);
        Assert.IsFalse(effects.Any(e => e.Name == "守備力ダウン"));
        Assert.IsTrue(effects.Any(e => e.Name == "攻撃力ダウン"));
        Assert.IsTrue(effects.Any(e => e.Name == "素早さダウン"));

        DestroyAll(created);
    }

    [Test]
    public void TryApply_Full_NoNoneFrame_NewIsGold_OverwritesMostRecent()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        FillWithSilverBuffs(manager, "a", 9, created);
        manager.TryApply("a", CreateBuff("最新のバフ", 3, EffectFrame.Silver, created));

        var result = manager.TryApply("a", CreateBuff("絶対の大魔導士", 5, EffectFrame.Gold, created));

        var effects = manager.GetActiveEffects("a");
        Assert.IsTrue(result);
        Assert.AreEqual(10, effects.Count);
        Assert.IsFalse(effects.Any(e => e.Name == "最新のバフ"));
        Assert.IsTrue(effects.Any(e => e.Name == "絶対の大魔導士"));

        DestroyAll(created);
    }

    [Test]
    public void TryApply_Full_NoNoneFrame_NewIsGold_SkipsGoldWhenMostRecentIsGold()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        FillWithSilverBuffs(manager, "a", 8, created);
        manager.TryApply("a", CreateBuff("2番目に新しいバフ", 3, EffectFrame.Silver, created));
        manager.TryApply("a", CreateBuff("最新の金枠", 3, EffectFrame.Gold, created));

        var result = manager.TryApply("a", CreateBuff("新しい金枠", 5, EffectFrame.Gold, created));

        var effects = manager.GetActiveEffects("a");
        Assert.IsTrue(result);
        Assert.AreEqual(10, effects.Count);
        Assert.IsTrue(effects.Any(e => e.Name == "最新の金枠"));
        Assert.IsFalse(effects.Any(e => e.Name == "2番目に新しいバフ"));
        Assert.IsTrue(effects.Any(e => e.Name == "新しい金枠"));

        DestroyAll(created);
    }

    [Test]
    public void TryApply_Full_AllGold_NewIsGold_Fails()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        for (var i = 0; i < 10; i++)
        {
            manager.TryApply("a", CreateBuff($"金枠{i}", 3, EffectFrame.Gold, created));
        }

        var result = manager.TryApply("a", CreateBuff("新しい金枠", 5, EffectFrame.Gold, created));

        Assert.IsFalse(result);
        Assert.AreEqual(10, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TurnEnded_DecrementsRemainingTurns_ForActingCharacterOnly()
    {
        var created = new List<Object>();
        var (manager, turnManager, player, enemy) = CreateManagerWithCharacters(created);
        manager.TryApply(player.Id, CreateBuff("加速", 2, EffectFrame.Silver, created));
        manager.TryApply(enemy.Id, CreateDebuff("攻撃力ダウン", 2, EffectFrame.None, created));

        turnManager.EndTurn(player);

        Assert.AreEqual(1, manager.GetActiveEffects(player.Id)[0].RemainingTurns);
        Assert.AreEqual(2, manager.GetActiveEffects(enemy.Id)[0].RemainingTurns);

        DestroyAll(created);
    }

    [Test]
    public void TurnEnded_RemovesEffect_WhenRemainingTurnsReachesZero()
    {
        var created = new List<Object>();
        var (manager, turnManager, player, _) = CreateManagerWithCharacters(created);
        manager.TryApply(player.Id, CreateBuff("気合", 1, EffectFrame.Silver, created));

        turnManager.EndTurn(player);

        Assert.AreEqual(0, manager.GetActiveEffects(player.Id).Count);

        DestroyAll(created);
    }

    // 効果が新規追加された場合、その効果自身のOnAppliedが対象キャラを引数に呼ばれる
    [Test]
    public void TryApply_InvokesOnApplied_WithResolvedTarget()
    {
        var created = new List<Object>();
        var (manager, _, player, _) = CreateManagerWithCharacters(created);
        var buff = CreateTrackingBuff("加速", created);

        manager.TryApply(player.Id, buff);

        Assert.AreEqual(1, buff.AppliedCount);
        Assert.AreEqual(player, buff.LastAppliedTarget);

        DestroyAll(created);
    }

    // 同名効果の上書きでは、古い方のOnRemovedと新しい方のOnAppliedが両方呼ばれる
    [Test]
    public void TryApply_OverwritingSameName_InvokesOnRemovedOnOldAndOnAppliedOnNew()
    {
        var created = new List<Object>();
        var (manager, _, player, _) = CreateManagerWithCharacters(created);
        var oldBuff = CreateTrackingBuff("加速", created);
        var newBuff = CreateTrackingBuff("加速", created);
        manager.TryApply(player.Id, oldBuff);

        manager.TryApply(player.Id, newBuff);

        Assert.AreEqual(1, oldBuff.RemovedCount);
        Assert.AreEqual(1, newBuff.AppliedCount);

        DestroyAll(created);
    }

    // Removeで取り除かれた効果のOnRemovedが呼ばれる
    [Test]
    public void Remove_InvokesOnRemoved()
    {
        var created = new List<Object>();
        var (manager, _, player, _) = CreateManagerWithCharacters(created);
        var buff = CreateTrackingBuff("加速", created);
        manager.TryApply(player.Id, buff);
        var active = manager.GetActiveEffects(player.Id)[0];

        manager.Remove(player.Id, active);

        Assert.AreEqual(1, buff.RemovedCount);

        DestroyAll(created);
    }

    // 持続ターン切れで自然消滅した効果もOnRemovedが呼ばれる
    [Test]
    public void TurnEnded_InvokesOnRemoved_WhenEffectExpires()
    {
        var created = new List<Object>();
        var (manager, turnManager, player, _) = CreateManagerWithCharacters(created);
        var buff = CreateTrackingBuff("気合", created, duration: 1);
        manager.TryApply(player.Id, buff);

        turnManager.EndTurn(player);

        Assert.AreEqual(1, buff.RemovedCount);

        DestroyAll(created);
    }

    static TrackingBuffDataAsset CreateTrackingBuff(string name, List<Object> created, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<TrackingBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.Silver;
        created.Add(asset);
        return asset;
    }

    // OnApplied/OnRemovedの呼び出し回数と引数を記録するテスト用バフ
    class TrackingBuffDataAsset : BuffDataAsset
    {
        public int AppliedCount { get; private set; }
        public int RemovedCount { get; private set; }
        public CharacterStatus LastAppliedTarget { get; private set; }

        public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
        {
            AppliedCount++;
            LastAppliedTarget = target;
        }

        public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
        {
            RemovedCount++;
        }
    }

    [Test]
    public void TryRemoveOneBuff_RemovesABuff_WhenPresent()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        manager.TryApply("a", CreateBuff("加速", 3, EffectFrame.Silver, created));

        var result = manager.TryRemoveOneBuff("a");

        Assert.IsTrue(result);
        Assert.AreEqual(0, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TryRemoveOneBuff_DoesNotRemoveDebuffs()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        manager.TryApply("a", CreateDebuff("攻撃力ダウン", 8, EffectFrame.None, created));

        var result = manager.TryRemoveOneBuff("a");

        Assert.IsFalse(result);
        Assert.AreEqual(1, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TryTransferOneBuff_MovesBuffFromSourceToDestination()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        manager.TryApply("a", CreateBuff("加速", 3, EffectFrame.Silver, created));

        var result = manager.TryTransferOneBuff("a", "b");

        Assert.IsTrue(result);
        Assert.AreEqual(0, manager.GetActiveEffects("a").Count);
        Assert.AreEqual(1, manager.GetActiveEffects("b").Count);
        Assert.AreEqual("加速", manager.GetActiveEffects("b")[0].Name);

        DestroyAll(created);
    }

    [Test]
    public void TryTransferOneBuff_ReturnsFalse_WhenSourceHasNoBuff()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);

        var result = manager.TryTransferOneBuff("a", "b");

        Assert.IsFalse(result);
        Assert.AreEqual(0, manager.GetActiveEffects("b").Count);

        DestroyAll(created);
    }

    [Test]
    public void TransferAllBuffs_MovesOnlyBuffs_AndReturnsCount()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        manager.TryApply("a", CreateBuff("加速", 3, EffectFrame.Silver, created));
        manager.TryApply("a", CreateBuff("気合", 3, EffectFrame.Silver, created));
        manager.TryApply("a", CreateDebuff("攻撃力ダウン", 8, EffectFrame.None, created));

        var count = manager.TransferAllBuffs("a", "b");

        Assert.AreEqual(2, count);
        Assert.AreEqual(1, manager.GetActiveEffects("a").Count);
        Assert.IsTrue(manager.GetActiveEffects("a").All(e => e.Asset is DebuffDataAsset));
        Assert.AreEqual(2, manager.GetActiveEffects("b").Count);
        Assert.IsTrue(manager.GetActiveEffects("b").All(e => e.Asset is BuffDataAsset));

        DestroyAll(created);
    }

    [Test]
    public void TransferAllDebuffs_MovesOnlyDebuffs_AndReturnsCount()
    {
        var created = new List<Object>();
        var manager = CreateManager(created);
        manager.TryApply("a", CreateBuff("加速", 3, EffectFrame.Silver, created));
        manager.TryApply("a", CreateDebuff("攻撃力ダウン", 8, EffectFrame.None, created));
        manager.TryApply("a", CreateDebuff("守備力ダウン", 8, EffectFrame.None, created));

        var count = manager.TransferAllDebuffs("a", "b");

        Assert.AreEqual(2, count);
        Assert.AreEqual(1, manager.GetActiveEffects("a").Count);
        Assert.IsTrue(manager.GetActiveEffects("a").All(e => e.Asset is BuffDataAsset));
        Assert.AreEqual(2, manager.GetActiveEffects("b").Count);
        Assert.IsTrue(manager.GetActiveEffects("b").All(e => e.Asset is DebuffDataAsset));

        DestroyAll(created);
    }

    static StatusEffectManager CreateManager(List<Object> created) => CreateManagerWithCharacters(created).manager;

    static (StatusEffectManager manager, TurnManager turnManager, CharacterStatus player, CharacterStatus enemy) CreateManagerWithCharacters(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 10f;
        player.HP = 100;
        EnsureId(player);
        created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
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

        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        return (manager, turnManager, playerStatus, enemyStatus);
    }

    static void FillWithSilverBuffs(StatusEffectManager manager, string characterId, int count, List<Object> created)
    {
        for (var i = 0; i < count; i++)
        {
            manager.TryApply(characterId, CreateBuff($"銀枠{i}", 3, EffectFrame.Silver, created));
        }
    }

    static BuffDataAsset CreateBuff(string name, int duration, EffectFrame frame, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        created.Add(asset);
        return asset;
    }

    static DebuffDataAsset CreateDebuff(string name, int duration, EffectFrame frame, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        created.Add(asset);
        return asset;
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
