using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class AttributeResistanceDownDebuffDataAsset_Test
{
    const float Delta = 0.0001f;

    // 該当属性のエントリが既にある場合、付与されるとその属性の耐性がAmount分だけ下がる
    [Test]
    public void OnApplied_ExistingEntry_ReducesResistanceByAmount()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f });

        debuff.OnApplied(target, null);

        Assert.AreEqual(0.175f, target.GetAttributeResistance(AttributeType.Fire), Delta);

        DestroyAll(created);
    }

    // 該当属性のエントリが無い(耐性0扱い)場合、付与されると-Amountのエントリが新規に追加される
    [Test]
    public void OnApplied_NoEntry_AddsNegativeAmountEntry()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget();

        debuff.OnApplied(target, null);

        Assert.AreEqual(-0.125f, target.GetAttributeResistance(AttributeType.Fire), Delta);

        DestroyAll(created);
    }

    // 他の属性のエントリだけがある場合も、該当属性に-Amountのエントリが追加され、他属性の値は変わらない
    [Test]
    public void OnApplied_OnlyOtherAttributeEntry_AddsEntryAndKeepsOther()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(new AttributeTypeResistanceEntry { Type = AttributeType.Water, Value = 0.5f });

        debuff.OnApplied(target, null);

        Assert.AreEqual(-0.125f, target.GetAttributeResistance(AttributeType.Fire), Delta);
        Assert.AreEqual(0.5f, target.GetAttributeResistance(AttributeType.Water), Delta);

        DestroyAll(created);
    }

    // 指定した属性以外のエントリは付与で変化しない
    [Test]
    public void OnApplied_DoesNotChangeOtherAttributes()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f },
            new AttributeTypeResistanceEntry { Type = AttributeType.Water, Value = 0.5f });

        debuff.OnApplied(target, null);

        Assert.AreEqual(0.5f, target.GetAttributeResistance(AttributeType.Water), Delta);

        DestroyAll(created);
    }

    // Attributeに別属性(水)を指定すれば、火ではなくその属性の耐性が下がる(クラス自体は属性を指定できる)
    [Test]
    public void OnApplied_UsesConfiguredAttribute()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Water, 0.2f, created);
        var target = CreateTarget(
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f },
            new AttributeTypeResistanceEntry { Type = AttributeType.Water, Value = 0.5f });

        debuff.OnApplied(target, null);

        Assert.AreEqual(0.3f, target.GetAttributeResistance(AttributeType.Fire), Delta);
        Assert.AreEqual(0.3f, target.GetAttributeResistance(AttributeType.Water), Delta);

        DestroyAll(created);
    }

    // 耐性が元から負(弱点)でも、Amount分さらに下がる
    [Test]
    public void OnApplied_NegativeResistance_ReducesFurther()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = -0.5f });

        debuff.OnApplied(target, null);

        Assert.AreEqual(-0.625f, target.GetAttributeResistance(AttributeType.Fire), Delta);

        DestroyAll(created);
    }

    // Amountが0なら、付与しても耐性は変わらない
    [Test]
    public void OnApplied_ZeroAmount_ResistanceUnchanged()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0f, created);
        var target = CreateTarget(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f });

        debuff.OnApplied(target, null);

        Assert.AreEqual(0.3f, target.GetAttributeResistance(AttributeType.Fire), Delta);

        DestroyAll(created);
    }

    // 解除されると、下げた分の耐性が元に戻る(既存エントリがあった場合)
    [Test]
    public void OnRemoved_ExistingEntry_RestoresResistance()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f });
        debuff.OnApplied(target, null);

        debuff.OnRemoved(target, null);

        Assert.AreEqual(0.3f, target.GetAttributeResistance(AttributeType.Fire), Delta);

        DestroyAll(created);
    }

    // エントリが無かった対象に付与→解除すると、耐性は0(未設定と同じ)に戻る
    [Test]
    public void OnRemoved_AfterApplyOnNoEntry_ResistanceBackToZero()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget();
        debuff.OnApplied(target, null);

        debuff.OnRemoved(target, null);

        Assert.AreEqual(0f, target.GetAttributeResistance(AttributeType.Fire), Delta);

        DestroyAll(created);
    }

    // 該当属性のエントリが無い状態で解除しても、何も起きない(例外を出さず、エントリも追加されない)
    [Test]
    public void OnRemoved_NoEntry_DoesNothing()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(new AttributeTypeResistanceEntry { Type = AttributeType.Water, Value = 0.5f });

        Assert.DoesNotThrow(() => debuff.OnRemoved(target, null));

        Assert.AreEqual(0f, target.GetAttributeResistance(AttributeType.Fire), Delta);
        Assert.AreEqual(1, target.AttributeResistance.Count);
        Assert.AreEqual(0.5f, target.GetAttributeResistance(AttributeType.Water), Delta);

        DestroyAll(created);
    }

    // 解除は他の属性のエントリに影響しない
    [Test]
    public void OnRemoved_DoesNotChangeOtherAttributes()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f },
            new AttributeTypeResistanceEntry { Type = AttributeType.Water, Value = 0.5f });
        debuff.OnApplied(target, null);

        debuff.OnRemoved(target, null);

        Assert.AreEqual(0.5f, target.GetAttributeResistance(AttributeType.Water), Delta);

        DestroyAll(created);
    }

    // 重ねがけ(同じデバフを2回付与)すると、Amount分が2回ぶん累積して下がる
    [Test]
    public void OnApplied_Twice_StacksReduction()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f });

        debuff.OnApplied(target, null);
        debuff.OnApplied(target, null);

        Assert.AreEqual(0.05f, target.GetAttributeResistance(AttributeType.Fire), Delta);

        DestroyAll(created);
    }

    // エントリが無い対象に2回付与しても、エントリが重複せず-2*Amountの1エントリにまとまる
    [Test]
    public void OnApplied_TwiceOnNoEntry_SingleEntryWithDoubleReduction()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget();

        debuff.OnApplied(target, null);
        debuff.OnApplied(target, null);

        Assert.AreEqual(-0.25f, target.GetAttributeResistance(AttributeType.Fire), Delta);
        Assert.AreEqual(1, target.AttributeResistance.Count);

        DestroyAll(created);
    }

    // 2回付与して1回だけ解除すると、1回ぶんだけ戻る
    [Test]
    public void OnRemoved_OnceAfterTwoApplies_RestoresOnlyOneAmount()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f });
        debuff.OnApplied(target, null);
        debuff.OnApplied(target, null);

        debuff.OnRemoved(target, null);

        Assert.AreEqual(0.175f, target.GetAttributeResistance(AttributeType.Fire), Delta);

        DestroyAll(created);
    }

    // 付与しても属性耐性以外のステータス(防御力)は変化しない
    [Test]
    public void OnApplied_DoesNotChangeDefense()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);
        var target = CreateTarget();

        debuff.OnApplied(target, null);

        Assert.AreEqual(10f, target.Defense);

        DestroyAll(created);
    }

    // 対象がnullでも例外を出さない(DefenseDownDebuffDataAssetと同じ扱い)
    [Test]
    public void OnApplied_NullTarget_DoesNotThrow()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);

        Assert.DoesNotThrow(() => debuff.OnApplied(null, null));

        DestroyAll(created);
    }

    // 対象がnullで解除しても例外を出さない(DefenseDownDebuffDataAssetと同じ扱い)
    [Test]
    public void OnRemoved_NullTarget_DoesNotThrow()
    {
        var created = new List<Object>();
        var debuff = CreateDebuff(AttributeType.Fire, 0.125f, created);

        Assert.DoesNotThrow(() => debuff.OnRemoved(null, null));

        DestroyAll(created);
    }

    static AttributeResistanceDownDebuffDataAsset CreateDebuff(AttributeType attribute, float amount, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<AttributeResistanceDownDebuffDataAsset>();
        asset.Attribute = attribute;
        asset.Amount = amount;
        created.Add(asset);
        return asset;
    }

    static CharacterStatus CreateTarget(params AttributeTypeResistanceEntry[] entries)
    {
        var target = new CharacterStatus("target", "Target", null, CharacterTeam.Enemy, 10f, 0f, 10f, 0);
        target.AttributeResistance = new List<AttributeTypeResistanceEntry>(entries);
        return target;
    }

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }
}
