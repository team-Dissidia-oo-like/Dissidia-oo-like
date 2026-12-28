using NUnit.Framework;
using UnityEngine;
using static ReleaseConditionTestHelper;

// 戦闘中の解除条件の進捗(属性ヒット数の「現在の回数/必要な回数」)が、戦闘の流れの中で正しく進むかを検証する。
// 発動させた攻撃のヒットは数えず、発動後に受けた同じ属性のヒットだけを数える。別属性は数えない。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパーの解除条件.md「ゲームとしての仕様」
//       (ヒット数の条件は止まってから累計。止めた攻撃自身のヒットは数えない)、
//       チケット #441「実装方針」(止まった後の攻撃を受けるたびに更新。必要数を超えて表示しない)
// 組み立ての前提は HpStopperBattleFixture を参照。敵はHP1000・止まるHP500。進捗のAPIは HpStopper_ReleaseProgress_Test の冒頭を参照。
public class HpStopperManager_ReleaseProgress_Test
{
    HpStopperBattleFixture _f;
    AttributeHitCountReleaseCondition _waterThreeHits;

    [SetUp]
    public void SetUp()
    {
        _waterThreeHits = ScriptableObject.CreateInstance<AttributeHitCountReleaseCondition>();
        SetPrivateField(_waterThreeHits, "_attribute", AttributeType.Water);
        SetPrivateField(_waterThreeHits, "_count", 3);

        _f = new HpStopperBattleFixture();
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _waterThreeHits));
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
        Object.DestroyImmediate(_waterThreeHits);
    }

    HpStopper Stopper => _f.Enemy.HpStopper;

    // 止まった瞬間の攻撃(水属性)のヒットは、発動より前の攻撃として数えないので、進捗は0/3のまま
    [Test]
    public void 発動させた水属性の攻撃のヒットは数えず進捗は0と必要回数()
    {
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 600);

        Assert.IsTrue(Stopper.IsActive, "前提: 発動しているはず");
        var progress = Stopper.GetHitCountProgress();
        Assert.AreEqual(0, progress.Value.Current);
        Assert.AreEqual(3, progress.Value.Required);
    }

    // 止まった後に水属性の攻撃を受けるたび、進捗が1ずつ進む
    [Test]
    public void 発動後の水属性のヒットは攻撃ごとに進捗へ加算される()
    {
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);
        Assert.AreEqual(1, Stopper.GetHitCountProgress().Value.Current);

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);
        Assert.AreEqual(2, Stopper.GetHitCountProgress().Value.Current);
    }

    // 条件の属性と違う属性の攻撃を受けても、水属性の進捗は進まない
    [Test]
    public void 別属性のヒットは進捗に加算されない()
    {
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        _f.PlayerAttacksEnemy(AttributeType.Fire, AttackType.Melee, 10, 10);

        Assert.AreEqual(1, Stopper.GetHitCountProgress().Value.Current);
    }

    // 必要回数に達して解除が予約されても、解除が確定するまでは表示対象のままで、進捗は必要回数になる
    [Test]
    public void 必要回数に達して解除が予約されても進捗が表示対象のまま()
    {
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        Assert.IsTrue(Stopper.HasPendingRelease, "前提: 解除が予約されているはず");
        Assert.IsTrue(Stopper.IsActive);
        Assert.AreEqual(3, Stopper.GetHitCountProgress().Value.Current);
    }

    // 解除が予約された後にさらに水属性の攻撃を受けても、表示される進捗は必要回数を超えない
    [Test]
    public void 予約後に追加で受けても進捗は必要回数を超えない()
    {
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10, 10, 10);

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        var progress = Stopper.GetHitCountProgress();
        Assert.AreEqual(3, progress.Value.Current);
        Assert.AreEqual(3, progress.Value.Required);
    }

    // 解除が確定すると止まっていないので、表示対象から外れる
    [Test]
    public void 解除が確定すると表示対象から外れる()
    {
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10, 10, 10);
        Assert.IsTrue(Stopper.HasPendingRelease, "前提: 解除が予約されているはず");

        Stopper.CommitPendingRelease();

        Assert.IsFalse(Stopper.IsActive);
    }
}
