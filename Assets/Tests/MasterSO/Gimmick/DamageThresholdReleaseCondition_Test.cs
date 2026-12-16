using NUnit.Framework;
using UnityEngine;
using static ReleaseConditionTestHelper;

// 解除条件「1回の攻撃で合計◯以上のダメージ」(DamageThresholdReleaseCondition)の判定を検証する。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパーの解除条件.md の表
//       「1回の攻撃でこの敵に与えた計算上のダメージの合計が指定値以上」、ゲームデータ トライオン(Hard)2段目(200以上)
// 設計書に無い前提: 設定項目「ダメージ」は [SerializeField] int _damage (既存の解除条件と同じくprivateのSerializeField)
public class DamageThresholdReleaseCondition_Test
{
    DamageThresholdReleaseCondition _condition;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<DamageThresholdReleaseCondition>();
        SetPrivateField(_condition, "_damage", 200);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
    }

    // 指定値200に対し、合計199は満たさず、ちょうど200と201は満たす(「以上」の境界)
    [TestCase(199, false)]
    [TestCase(200, true)]
    [TestCase(201, true)]
    public void ShouldRelease_合計ダメージが指定値以上なら満たす(int totalDamage, bool expected)
    {
        var result = _condition.ShouldRelease(null, Attack(totalDamage: totalDamage));

        Assert.AreEqual(expected, result);
    }

    // 合計ダメージが0(ダメージを与えていない)なら満たさない
    [Test]
    public void ShouldRelease_合計ダメージが0なら満たさない()
    {
        var result = _condition.ShouldRelease(null, Attack(totalDamage: 0));

        Assert.IsFalse(result);
    }

    // 1発ごとのダメージではなく合計で見る: 3ヒットで合計210なら(1発あたり70でも)満たす
    [Test]
    public void ShouldRelease_複数ヒットの合計で判定する()
    {
        var result = _condition.ShouldRelease(null, Attack(totalDamage: 210, hitCount: 3, cumulativeAttributeHitCount: 3));

        Assert.IsTrue(result);
    }

    // ダメージの条件は属性・攻撃タイプを問わない: 火属性の魔法でも水属性の遠距離物理でも、合計が足りれば満たす
    [TestCase(AttributeType.Fire, AttackType.Magic)]
    [TestCase(AttributeType.Water, AttackType.Ranged)]
    [TestCase(AttributeType.None, AttackType.Melee)]
    public void ShouldRelease_属性と攻撃タイプを問わない(AttributeType attribute, AttackType attackType)
    {
        var result = _condition.ShouldRelease(null, Attack(attribute, attackType, totalDamage: 200));

        Assert.IsTrue(result);
    }

    // 状態を持たない判定なので、同じ攻撃で2回判定しても結果は変わらない
    [Test]
    public void ShouldRelease_同じ攻撃で2回判定しても結果は変わらない()
    {
        var attack = Attack(totalDamage: 200);

        var first = _condition.ShouldRelease(null, attack);
        var second = _condition.ShouldRelease(null, attack);

        Assert.IsTrue(first);
        Assert.AreEqual(first, second);
    }

    // 指定値を変えればその値で判定する: 指定値50なら合計50で満たし、49では満たさない
    [TestCase(49, false)]
    [TestCase(50, true)]
    public void ShouldRelease_設定した指定値で判定する(int totalDamage, bool expected)
    {
        SetPrivateField(_condition, "_damage", 50);

        var result = _condition.ShouldRelease(null, Attack(totalDamage: totalDamage));

        Assert.AreEqual(expected, result);
    }
}
