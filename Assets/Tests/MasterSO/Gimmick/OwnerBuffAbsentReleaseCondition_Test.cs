using NUnit.Framework;
using UnityEngine;
using static ReleaseConditionTestHelper;

// 解除条件「この敵(ストッパーの持ち主)にバフが1つも付いていない」(OwnerBuffAbsentReleaseCondition)の判定を検証する。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパーの解除条件.md の表(設定項目なし)、
//       ゲームデータ モリコー(Hard)2段目(バフが無いときに属性攻撃。追い風・誇示が付いている間は解除できない)
// 設計書に無い前提: 判定は HpStopperAttackInfo.OwnerBuffState.BuffCount で行う
public class OwnerBuffAbsentReleaseCondition_Test
{
    OwnerBuffAbsentReleaseCondition _condition;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<OwnerBuffAbsentReleaseCondition>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
    }

    // 持ち主にバフが1つも付いていなければ満たす
    [Test]
    public void ShouldRelease_持ち主にバフが無ければ満たす()
    {
        var result = _condition.ShouldRelease(null, Attack(owner: new FakeBuffState()));

        Assert.IsTrue(result);
    }

    // 持ち主にバフが1つでも付いていれば満たさない(0-1-Nの1)
    [Test]
    public void ShouldRelease_持ち主にバフが1つでもあれば満たさない()
    {
        var owner = new FakeBuffState();
        owner.BuffIds.Add("追い風");

        var result = _condition.ShouldRelease(null, Attack(owner: owner));

        Assert.IsFalse(result);
    }

    // 持ち主にバフが複数付いていても満たさない(0-1-NのN。追い風と誇示)
    [Test]
    public void ShouldRelease_持ち主にバフが複数あれば満たさない()
    {
        var owner = new FakeBuffState();
        owner.BuffIds.Add("追い風");
        owner.BuffIds.Add("誇示");

        var result = _condition.ShouldRelease(null, Attack(owner: owner));

        Assert.IsFalse(result);
    }

    // 見るのはバフだけ: 持ち主にデバフしか付いていなければ満たす
    [Test]
    public void ShouldRelease_デバフは数えない()
    {
        var owner = new FakeBuffState();
        owner.DebuffIds.Add("粘性オイル");

        var result = _condition.ShouldRelease(null, Attack(owner: owner));

        Assert.IsTrue(result);
    }

    // 見るのは持ち主だけ: 攻撃者にバフが付いていても、持ち主に無ければ満たす
    [Test]
    public void ShouldRelease_攻撃者のバフは見ない()
    {
        var attacker = new FakeBuffState();
        attacker.BuffIds.Add("加速");

        var result = _condition.ShouldRelease(null, Attack(attacker: attacker, owner: new FakeBuffState()));

        Assert.IsTrue(result);
    }

    // 「攻撃を受けたこと」自体を見ないので、属性・攻撃タイプに関係なく満たす(単独で設定すると最初の攻撃で解除される仕様)
    [TestCase(AttributeType.None, AttackType.Melee)]
    [TestCase(AttributeType.Fire, AttackType.Magic)]
    public void ShouldRelease_属性と攻撃タイプを問わない(AttributeType attribute, AttackType attackType)
    {
        var result = _condition.ShouldRelease(null, Attack(attribute, attackType, owner: new FakeBuffState()));

        Assert.IsTrue(result);
    }
}
