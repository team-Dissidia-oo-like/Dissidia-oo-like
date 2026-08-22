using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class AttackDownDebuffDataAsset_Test
{
    // 付与されると、対象の攻撃力がAmount分だけ下がる
    [Test]
    public void OnApplied_ReducesTargetAttackByAmount()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(3f, created);
        var target = new CharacterStatus("target", "Target", null, CharacterTeam.Enemy, 10f, 10f, 0f, 0);

        debuff.OnApplied(target, null);

        Assert.AreEqual(7f, target.Attack);

        DestroyAll(created);
    }

    // 解除されると、下げた分の攻撃力が元に戻る
    [Test]
    public void OnRemoved_RestoresTargetAttack()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(3f, created);
        var target = new CharacterStatus("target", "Target", null, CharacterTeam.Enemy, 10f, 10f, 0f, 0);
        debuff.OnApplied(target, null);

        debuff.OnRemoved(target, null);

        Assert.AreEqual(10f, target.Attack);

        DestroyAll(created);
    }

    static AttackDownDebuffDataAsset CreateDebuff(float amount, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<AttackDownDebuffDataAsset>();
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
