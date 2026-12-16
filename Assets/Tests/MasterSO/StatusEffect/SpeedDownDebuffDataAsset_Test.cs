using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SpeedDownDebuffDataAsset_Test
{
    // 付与されると、対象の素早さがAmount分だけ下がる
    [Test]
    public void OnApplied_ReducesTargetSpeedByAmount()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(3f, created);
        var target = new CharacterStatus("target", "Target", null, CharacterTeam.Enemy, 10f, 0f, 0f, 0);

        debuff.OnApplied(target, null);

        Assert.AreEqual(7f, target.Speed);

        DestroyAll(created);
    }

    // 解除されると、下げた分の素早さが元に戻る
    [Test]
    public void OnRemoved_RestoresTargetSpeed()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(3f, created);
        var target = new CharacterStatus("target", "Target", null, CharacterTeam.Enemy, 10f, 0f, 0f, 0);
        debuff.OnApplied(target, null);

        debuff.OnRemoved(target, null);

        Assert.AreEqual(10f, target.Speed);

        DestroyAll(created);
    }

    static SpeedDownDebuffDataAsset CreateDebuff(float amount, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<SpeedDownDebuffDataAsset>();
        asset.Amount = amount;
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
