using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class StatusEffectManager_Test
{
    [Test]
    public void TryApply_AddsEffect_WhenUnderCapacity()
    {
        var manager = new StatusEffectManager();
        var created = new List<Object>();
        var buff = CreateBuff("加速", 3, EffectFrame.Silver, created);

        var result = manager.TryApply("a", buff);

        Assert.IsTrue(result);
        Assert.AreEqual(1, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TryApply_OverwritesSameName_RegardlessOfFrame()
    {
        var manager = new StatusEffectManager();
        var created = new List<Object>();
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
        var manager = new StatusEffectManager();
        var created = new List<Object>();
        FillWithSilverBuffs(manager, "a", 10, created);

        var result = manager.TryApply("a", CreateDebuff("攻撃力ダウン", 8, EffectFrame.None, created));

        Assert.IsFalse(result);
        Assert.AreEqual(10, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TryApply_Full_NoNoneFrame_NewIsSilver_Fails()
    {
        var manager = new StatusEffectManager();
        var created = new List<Object>();
        FillWithSilverBuffs(manager, "a", 10, created);

        var result = manager.TryApply("a", CreateBuff("反撃の構え", 5, EffectFrame.Silver, created));

        Assert.IsFalse(result);
        Assert.AreEqual(10, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
    }

    [Test]
    public void TryApply_Full_WithNoneFrame_NewOverwritesMostRecentNoneFrame()
    {
        var manager = new StatusEffectManager();
        var created = new List<Object>();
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
        var manager = new StatusEffectManager();
        var created = new List<Object>();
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
        var manager = new StatusEffectManager();
        var created = new List<Object>();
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
        var manager = new StatusEffectManager();
        var created = new List<Object>();
        for (var i = 0; i < 10; i++)
        {
            manager.TryApply("a", CreateBuff($"金枠{i}", 3, EffectFrame.Gold, created));
        }

        var result = manager.TryApply("a", CreateBuff("新しい金枠", 5, EffectFrame.Gold, created));

        Assert.IsFalse(result);
        Assert.AreEqual(10, manager.GetActiveEffects("a").Count);

        DestroyAll(created);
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

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }
}
