using NUnit.Framework;
using UnityEngine;
using static ActivationConditionTestHelper;

// 発動条件「その属性が弱点の相手がいる」(AttributeWeakOpponentConditionDataAsset)の判定を、
// 設計書(Spec-Documents システム/敵AI/発動条件.md)に沿って検証する。
// 仕様: 生きている相手に、設定した属性が弱点(耐性が0未満)のキャラが1体以上いれば成立。
// 設計書に無い前提: 設定項目「属性」は public AttributeType Attribute フィールド(AbilityDataAssetと同じくpublicフィールドで持つ想定)
public class AttributeWeakOpponentConditionDataAsset_Test
{
    AttributeWeakOpponentConditionDataAsset _condition;
    AbilityDataAsset _ability;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<AttributeWeakOpponentConditionDataAsset>();
        _condition.Attribute = AttributeType.Fire;
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
        Object.DestroyImmediate(_ability);
    }

    // 設定した属性の耐性が0未満(弱点)の相手がいれば成立する(境界: -0.01)
    [TestCase(-0.01f)]
    [TestCase(-0.5f)]
    public void IsSatisfied_設定属性の耐性が0未満の相手がいれば成立する(float resistance)
    {
        var target = PlayerWithResistance("p0", AttributeType.Fire, resistance);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 設定した属性の耐性がちょうど0の相手は弱点ではない(境界)
    [Test]
    public void IsSatisfied_耐性がちょうど0なら成立しない()
    {
        var target = PlayerWithResistance("p0", AttributeType.Fire, 0f);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 設定した属性の耐性が0より大きい相手は弱点ではない
    [Test]
    public void IsSatisfied_耐性が正なら成立しない()
    {
        var target = PlayerWithResistance("p0", AttributeType.Fire, 0.5f);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 属性耐性が未設定(耐性0扱い)の相手は弱点ではない
    [Test]
    public void IsSatisfied_属性耐性が未設定の相手は弱点ではない()
    {
        var target = Player("p0");

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 別の属性が弱点でも、設定した属性が弱点でなければ成立しない
    [Test]
    public void IsSatisfied_別の属性だけが弱点なら成立しない()
    {
        var target = PlayerWithResistance("p0", AttributeType.Water, -0.5f);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 設定した属性(ここでは水)に従って判定する
    [Test]
    public void IsSatisfied_設定した属性に従って判定する()
    {
        _condition.Attribute = AttributeType.Water;
        var target = PlayerWithResistance("p0", AttributeType.Water, -0.5f);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 相手が複数いる場合、1体でも弱点の相手がいれば成立する
    [Test]
    public void IsSatisfied_弱点の相手が1体でもいれば成立する()
    {
        var normal = Player("p0");
        var weak = PlayerWithResistance("p1", AttributeType.Fire, -0.5f);
        var resistant = PlayerWithResistance("p2", AttributeType.Fire, 0.5f);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), _ability, normal, weak, resistant)));
    }

    // 生きている相手が1人もいなければ成立しない
    [Test]
    public void IsSatisfied_相手がいなければ成立しない()
    {
        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability)));
    }
}
