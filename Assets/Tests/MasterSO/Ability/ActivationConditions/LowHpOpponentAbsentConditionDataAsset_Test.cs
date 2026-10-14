using NUnit.Framework;
using UnityEngine;
using static ActivationConditionTestHelper;

// 発動条件「HPが指定割合以下の相手がいない」(LowHpOpponentAbsentConditionDataAsset)の判定を、
// 設計書(Spec-Documents システム/敵AI/発動条件.md)に沿って検証する。
// 仕様: 生きている相手に、HPが指定割合以下のキャラが1体もいなければ成立。ちょうど半分(割合0.5)も「以下」に含む。
// 設計書に無い前提: 設定項目「HP割合」は public float HpRatio フィールド(0.5 = 最大HPの半分)
public class LowHpOpponentAbsentConditionDataAsset_Test
{
    LowHpOpponentAbsentConditionDataAsset _condition;
    AbilityDataAsset _ability;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<LowHpOpponentAbsentConditionDataAsset>();
        _condition.HpRatio = 0.5f;
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
        Object.DestroyImmediate(_ability);
    }

    // 相手が全員HP満タンなら成立する
    [Test]
    public void IsSatisfied_全員HP満タンなら成立する()
    {
        var a = PlayerWithHp("p0", 100, 100);
        var b = PlayerWithHp("p1", 100, 100);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), _ability, a, b)));
    }

    // 最大HP100の相手について、現在HPが半分を超えていれば成立、ちょうど半分(50)以下なら不成立(境界)
    [TestCase(51, true)]
    [TestCase(50, false)]
    [TestCase(49, false)]
    [TestCase(1, false)]
    public void IsSatisfied_現在HPがちょうど半分の相手もHP半分以下に含む(int currentHp, bool expected)
    {
        var target = PlayerWithHp("p0", 100, currentHp);

        Assert.AreEqual(expected, _condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 最大HPが奇数(101)の場合、半分は50.5なので、現在HP51は半分を超え・50は半分以下
    [TestCase(51, true)]
    [TestCase(50, false)]
    public void IsSatisfied_最大HPが奇数の場合の境界(int currentHp, bool expected)
    {
        var target = PlayerWithHp("p0", 101, currentHp);

        Assert.AreEqual(expected, _condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 相手が複数いる場合、1体でもHP半分以下の相手がいれば成立しない
    [Test]
    public void IsSatisfied_HP半分以下の相手が1体でもいれば成立しない()
    {
        var healthy = PlayerWithHp("p0", 100, 100);
        var low = PlayerWithHp("p1", 100, 50);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), _ability, healthy, low)));
    }

    // 設定したHP割合に従って判定する: 割合0.3なら、最大HP100で現在HP31は成立・30は不成立
    [TestCase(31, true)]
    [TestCase(30, false)]
    public void IsSatisfied_設定したHP割合に従って判定する(int currentHp, bool expected)
    {
        _condition.HpRatio = 0.3f;
        var target = PlayerWithHp("p0", 100, currentHp);

        Assert.AreEqual(expected, _condition.IsSatisfied(Context(Enemy(), _ability, target)));
    }
}
