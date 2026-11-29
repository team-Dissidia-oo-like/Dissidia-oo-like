using System.Linq;
using NUnit.Framework;

// HpStopperが何段目か(0始まり)を持ち、BattleMemberManagerが段を作るときにEnemyDataAsset.HpStoppersの並び順で番号を振ることを検証する。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパー.md「登場クラス」(HpStopperは何段目か(0始まり)も持つ。BattleMemberManagerが段の番号を振る)、
//       設計判断/敵AI/README.md D-286
// 設計書に無い前提: 段の番号は HpStopper の int StageIndex プロパティ
// 組み立ての前提は HpStopperBattleFixture の冒頭コメントを参照
public class HpStopper_StageIndex_Test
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

    // 1段だけの敵では、その段の番号は0
    [Test]
    public void 段が1つなら番号は0()
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _f.CreateRecorder(false)));

        Assert.AreEqual(0, _f.Enemy.HpStopper.StageIndex);
    }

    // 3段の敵(トライオンHard相当)では、今の段が0、控えの段が並び順に1・2
    [Test]
    public void 段が3つなら並び順に0から番号が振られる()
    {
        _f.Build(5000, 100f,
            HpStopperBattleFixture.Stage(3750, _f.CreateRecorder(false)),
            HpStopperBattleFixture.Stage(2500, _f.CreateRecorder(false)),
            HpStopperBattleFixture.Stage(1250, _f.CreateRecorder(false)));

        Assert.AreEqual(0, _f.Enemy.HpStopper.StageIndex);
        CollectionAssert.AreEqual(new[] { 1, 2 }, _f.Enemy.HpStopperQueue.Select(s => s.StageIndex).ToArray());
    }

    // 1段目の解除が確定すると今の段が2段目に差し替わり、その番号は1
    [Test]
    public void 一段目の解除が確定すると今の段の番号は1()
    {
        var first = _f.CreateRecorder(true);
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, first), HpStopperBattleFixture.Stage(250, _f.CreateRecorder(false)));
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);

        _f.Manager.CommitPendingReleases();

        Assert.AreEqual(1, _f.Enemy.HpStopper.StageIndex);
    }

    // 番号は止まるHPの値によらず並び順で決まる(D-286): 止まるHPを変えても番号は変わらない
    [TestCase(600)]
    [TestCase(900)]
    public void 番号は止まるHPの値によらない(int firstStopHp)
    {
        _f.Build(1000, 100f,
            HpStopperBattleFixture.Stage(firstStopHp, _f.CreateRecorder(false)),
            HpStopperBattleFixture.Stage(300, _f.CreateRecorder(false)));

        Assert.AreEqual(0, _f.Enemy.HpStopper.StageIndex);
        Assert.AreEqual(1, _f.Enemy.HpStopperQueue.Peek().StageIndex);
    }
}
