using NUnit.Framework;

// 1段に解除条件を複数設定したときのAND判定(D-283)と、解除条件の配列による「その段は無し」の判定を検証する。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパーの解除条件.md「概要」(すべて満たしたときだけ解除)、
//       システム/Battle/敵ギミック/README.md「共通の気をつける点」(条件アセットの配列が空・null要素しか無いなら、その段は無し)
// 組み立ての前提は HpStopperBattleFixture の冒頭コメントを参照。敵はHP1000・止まるHP500
public class HpStopperManager_ReleaseConditions_Test
{
    HpStopperBattleFixture _f;

    [SetUp]
    public void SetUp()
    {
        _f = new HpStopperBattleFixture();
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // 止めてから1回攻撃し、解除が予約されたかを返す
    bool AttackAfterStopped()
    {
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);
        return _f.Enemy.HpStopper.HasPendingRelease;
    }

    // 解除条件が要素1つの配列なら、その条件を満たしたときに解除が予約される(既存の敵のアセットを移した形)
    [TestCase(true)]
    [TestCase(false)]
    public void 条件が1つなら_その条件の結果で予約される(bool result)
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _f.CreateRecorder(result)));

        Assert.AreEqual(result, AttackAfterStopped());
    }

    // 2つの条件の組み合わせ(デシジョンテーブル): 両方満たしたときだけ予約され、片方でも満たさなければ予約されない
    [TestCase(true, true, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, false)]
    public void 条件が2つなら_すべて満たしたときだけ予約される(bool first, bool second, bool expected)
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _f.CreateRecorder(first), _f.CreateRecorder(second)));

        Assert.AreEqual(expected, AttackAfterStopped());
    }

    // 3つの条件のうち最後の1つだけ満たさなくても予約されない(配列の末尾まで見ている)
    [Test]
    public void 条件が3つで最後だけ満たさなければ予約されない()
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _f.CreateRecorder(true), _f.CreateRecorder(true), _f.CreateRecorder(false)));

        Assert.IsFalse(AttackAfterStopped());
    }

    // 解除条件を満たさず予約されなかった段は、後の攻撃ですべて満たせば予約される(累計の条件と組み合わせた段の進み方)
    [Test]
    public void 一度満たさなくても後の攻撃ですべて満たせば予約される()
    {
        var first = _f.CreateRecorder(true);
        var second = _f.CreateRecorder(false);
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, first, second));
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);
        Assert.IsFalse(_f.Enemy.HpStopper.HasPendingRelease, "前提: 片方を満たさないのに予約された");

        second.Result = true;
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        Assert.IsTrue(_f.Enemy.HpStopper.HasPendingRelease);
    }

    // 解除条件の配列が空の段は「その段は無し」: ストッパーを持たない敵になる
    [Test]
    public void 解除条件の配列が空ならその段は無い()
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500));

        Assert.IsNull(_f.Enemy.HpStopper);
    }

    // 解除条件の配列がnull要素しか無い段も「その段は無し」
    [Test]
    public void 解除条件の配列がnull要素だけならその段は無い()
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, (HpStopperReleaseCondition)null));

        Assert.IsNull(_f.Enemy.HpStopper);
    }

    // 「無し」の段は飛ばされ、次の有効な段が先頭(今の段)になる
    [Test]
    public void 無しの段は飛ばして次の段が今の段になる()
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(750), HpStopperBattleFixture.Stage(500, _f.CreateRecorder(false)));

        Assert.AreEqual(500, _f.Enemy.HpStopper.StopHp);
        Assert.AreEqual(0, _f.Enemy.HpStopperQueue.Count);
    }
}
