using NUnit.Framework;
using UnityEngine;
using static ReleaseConditionTestHelper;

// 解除条件「指定した属性のヒットを累計◯回以上」(AttributeHitCountReleaseCondition)の判定を検証する。
// 累計そのものはHpStopperが持ち、HpStopperAttackInfoに載った値(この攻撃の分を足した後の、同じ属性の累計)を見るだけ(D-282)。
// 累計の進み方はHpStopperManager_AttackInfo_Testで検証する。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパーの解除条件.md の表と「解除条件に渡る攻撃の情報」、
//       ゲームデータ トライオン(Hard)3段目(水属性を累計3ヒット)
// 設計書に無い前提: 設定項目「属性・回数」は [SerializeField] AttributeType _attribute / [SerializeField] int _count
public class AttributeHitCountReleaseCondition_Test
{
    AttributeHitCountReleaseCondition _condition;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<AttributeHitCountReleaseCondition>();
        SetPrivateField(_condition, "_attribute", AttributeType.Water);
        SetPrivateField(_condition, "_count", 3);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
    }

    // 水属性3回の指定に対し、水属性の累計2は満たさず、ちょうど3と4は満たす(「以上」の境界)
    [TestCase(2, false)]
    [TestCase(3, true)]
    [TestCase(4, true)]
    public void ShouldRelease_指定属性の累計ヒット数が指定回数以上なら満たす(int cumulative, bool expected)
    {
        var result = _condition.ShouldRelease(null, Attack(AttributeType.Water, cumulativeAttributeHitCount: cumulative));

        Assert.AreEqual(expected, result);
    }

    // 攻撃の属性が指定と違えば、載っている累計(その攻撃の属性の累計)が指定回数以上でも満たさない
    [TestCase(AttributeType.Fire)]
    [TestCase(AttributeType.None)]
    public void ShouldRelease_攻撃の属性が指定と違えば満たさない(AttributeType attribute)
    {
        var result = _condition.ShouldRelease(null, Attack(attribute, cumulativeAttributeHitCount: 10));

        Assert.IsFalse(result);
    }

    // 1回の攻撃のヒット数ではなく累計で見る: この攻撃は1ヒットでも、累計が3なら満たす(水刃2ヒット→アクアバレット1ヒット相当)
    [Test]
    public void ShouldRelease_今回のヒット数ではなく累計で判定する()
    {
        var result = _condition.ShouldRelease(null, Attack(AttributeType.Water, hitCount: 1, cumulativeAttributeHitCount: 3));

        Assert.IsTrue(result);
    }

    // 1回の攻撃で3ヒット(アクアバレット)なら、累計も3になり1回で満たす
    [Test]
    public void ShouldRelease_1回の攻撃で指定回数に達すれば満たす()
    {
        var result = _condition.ShouldRelease(null, Attack(AttributeType.Water, hitCount: 3, cumulativeAttributeHitCount: 3));

        Assert.IsTrue(result);
    }

    // 攻撃タイプは問わない: 水属性なら近接物理・遠距離物理・魔法のどれでも数で判定する
    [TestCase(AttackType.Melee)]
    [TestCase(AttackType.Ranged)]
    [TestCase(AttackType.Magic)]
    public void ShouldRelease_攻撃タイプを問わない(AttackType attackType)
    {
        var result = _condition.ShouldRelease(null, Attack(AttributeType.Water, attackType, cumulativeAttributeHitCount: 3));

        Assert.IsTrue(result);
    }

    // 無属性も指定できる: 無属性2回の指定なら、無属性の累計2で満たす
    [Test]
    public void ShouldRelease_無属性も指定できる()
    {
        SetPrivateField(_condition, "_attribute", AttributeType.None);
        SetPrivateField(_condition, "_count", 2);

        var result = _condition.ShouldRelease(null, Attack(AttributeType.None, cumulativeAttributeHitCount: 2));

        Assert.IsTrue(result);
    }

    // 状態を持たない判定なので、同じ攻撃で2回判定しても累計が進んだことにはならない(1回目に満たさなければ2回目も満たさない)
    [Test]
    public void ShouldRelease_条件アセット自身は累計を持たない()
    {
        var attack = Attack(AttributeType.Water, cumulativeAttributeHitCount: 2);

        _condition.ShouldRelease(null, attack);
        var second = _condition.ShouldRelease(null, attack);

        Assert.IsFalse(second);
    }
}
