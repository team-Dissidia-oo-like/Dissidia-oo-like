using NUnit.Framework;
using UnityEngine;
using static ActivationConditionTestHelper;

// 発動条件「その属性の耐性が0以上の相手が指定数以上いる」(AttributeResistantOpponentCountConditionDataAsset)の判定を、
// 設計書(Spec-Documents システム/敵AI/発動条件.md)に沿って検証する。
// 仕様: 生きている相手に、設定した属性の耐性が0以上のキャラが指定数以上いれば成立。
// 設計書に無い前提: 設定項目は public AttributeType Attribute と public int RequiredCount(体数)フィールド
public class AttributeResistantOpponentCountConditionDataAsset_Test
{
    AttributeResistantOpponentCountConditionDataAsset _condition;
    AbilityDataAsset _ability;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<AttributeResistantOpponentCountConditionDataAsset>();
        _condition.Attribute = AttributeType.Fire;
        _condition.RequiredCount = 2;
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
        Object.DestroyImmediate(_ability);
    }

    // 耐性がちょうど0の相手も「0以上」に数える(境界): 0の相手が2体で、指定数2に達して成立する
    [Test]
    public void IsSatisfied_耐性ちょうど0の相手も数に入る()
    {
        var a = PlayerWithResistance("p0", AttributeType.Fire, 0f);
        var b = PlayerWithResistance("p1", AttributeType.Fire, 0f);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), _ability, a, b)));
    }

    // 属性耐性が未設定(耐性0扱い)の相手も「0以上」に数える
    [Test]
    public void IsSatisfied_属性耐性が未設定の相手も数に入る()
    {
        var a = Player("p0");
        var b = Player("p1");

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), _ability, a, b)));
    }

    // 耐性が0未満(弱点)の相手は数に入らない(境界: -0.01)。0以上が1体だけなので指定数2に届かず不成立
    [Test]
    public void IsSatisfied_耐性が0未満の相手は数に入らない()
    {
        var resistant = PlayerWithResistance("p0", AttributeType.Fire, 0f);
        var weak = PlayerWithResistance("p1", AttributeType.Fire, -0.01f);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability, resistant, weak)));
    }

    // 0以上の相手が指定数より多くても成立する(3体中2体が0以上で、指定数2以上)
    [Test]
    public void IsSatisfied_0以上の相手が指定数以上いれば成立する()
    {
        var positive = PlayerWithResistance("p0", AttributeType.Fire, 0.5f);
        var zero = PlayerWithResistance("p1", AttributeType.Fire, 0f);
        var weak = PlayerWithResistance("p2", AttributeType.Fire, -0.5f);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), _ability, positive, zero, weak)));
    }

    // 0以上の相手が指定数に1足りなければ成立しない(境界: 指定数3に対して2体)
    [Test]
    public void IsSatisfied_0以上の相手が指定数に1足りなければ成立しない()
    {
        _condition.RequiredCount = 3;
        var a = PlayerWithResistance("p0", AttributeType.Fire, 0f);
        var b = PlayerWithResistance("p1", AttributeType.Fire, 0.5f);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability, a, b)));
    }

    // 設定した属性の耐性だけを見る: 別属性(水)が弱点でも、火の耐性が0なら数に入る
    [Test]
    public void IsSatisfied_設定した属性の耐性だけを見る()
    {
        var a = PlayerWithResistance("p0", AttributeType.Water, -0.5f);
        var b = PlayerWithResistance("p1", AttributeType.Water, -0.5f);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), _ability, a, b)));
    }

    // 設定した属性(ここでは水)に従って判定する: 水が弱点の相手は数に入らない
    [Test]
    public void IsSatisfied_設定した属性に従って判定する()
    {
        _condition.Attribute = AttributeType.Water;
        var a = PlayerWithResistance("p0", AttributeType.Water, -0.5f);
        var b = PlayerWithResistance("p1", AttributeType.Water, 0f);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability, a, b)));
    }

    // 生きている相手が1人もいなければ(指定数1でも)成立しない
    [Test]
    public void IsSatisfied_相手がいなければ成立しない()
    {
        _condition.RequiredCount = 1;

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability)));
    }
}
