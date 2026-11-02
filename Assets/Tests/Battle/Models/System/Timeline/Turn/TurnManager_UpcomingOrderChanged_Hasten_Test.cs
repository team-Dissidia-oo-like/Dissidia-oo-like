using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// TurnManager.UpcomingOrderChanged が、行動順の繰り上げ(TurnOrderCalculator.Hastened)も行動順遅延(Delayed)と同じく購読して並びを流すことの検証。
// 根拠: チケット#364 実装方針「1. 加速 > 行動順」(書き換えたときだけ Hastened を発火する。TurnManager は Delayed と同じく購読して並びを更新する)
// Delayed のときの流し方(手番の途中だけ流す・並びの中身)は TurnManager_UpcomingOrderChanged_Test を参照。ここでは Hastened でも同じに流れることだけ確かめる。
// フィクスチャ: 味方1(Speed15)・敵1(Speed10)、初期ゲージ0。最初の行動者は味方(fast)。
//   AdvanceTurn 直後の予測は 敵(slow)→味方(fast)→...。fast を Hasten すると slow より前に来る。slow は先頭なので Hasten しても何も変わらない
public class TurnManager_UpcomingOrderChanged_Hasten_Test
{
    ReductionBattleFixture _f;
    TurnManager _turnManager;
    TurnOrderCalculator _calculator;
    CharacterStatus _fast;
    CharacterStatus _slow;
    List<IReadOnlyList<TurnNode>> _received;
    System.IDisposable _subscription;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _fast = _f.Players[0];
        _slow = _f.Enemies[0];
        _fast.Speed = 15f;
        _slow.Speed = 10f;
        _fast.NextTurnCount = 0f;
        _slow.NextTurnCount = 0f;
        _turnManager = _f.TurnManager;
        _calculator = _f.TurnOrderCalculator;
        _received = new List<IReadOnlyList<TurnNode>>();
        _subscription = _turnManager.UpcomingOrderChanged.Subscribe(_received.Add);
    }

    [TearDown]
    public void TearDown()
    {
        _subscription.Dispose();
        _f.Dispose();
    }

    // 手番の途中(AdvanceTurn後・EndTurn前)にHastenが書き換えると、新しい並びが1回だけ流れる
    [Test]
    public void UpcomingOrderChanged_手番の途中にHastenが書き換えると1回流れる()
    {
        var actor = _turnManager.AdvanceTurn();
        Assert.AreSame(_fast, actor, "前提: 最初の行動者は味方(fast)");

        _calculator.Hasten(_fast, _f.Characters);

        Assert.AreEqual(1, _received.Count);
    }

    // 流れる並びは、先頭が今の行動者で、その後ろはHasten後の予測(fastがslowより前)になる
    [Test]
    public void UpcomingOrderChanged_Hasten後の並びが流れる()
    {
        _turnManager.AdvanceTurn();
        var beforeHasten = _calculator.Simulate(_f.Characters, 2);
        Assert.AreEqual(new[] { _slow, _fast }, beforeHasten.Select(n => n.Actor).ToArray(), "前提: Hasten前、行動者の次は slow → fast");

        _calculator.Hasten(_fast, _f.Characters);

        var emitted = _received[0];
        Assert.AreSame(_fast, emitted[0].Actor, "先頭は今の行動者(fast)");
        Assert.AreSame(_fast, emitted[1].Actor, "Hasten後、行動者の次はfast");
        Assert.AreSame(_slow, emitted[2].Actor, "その次がslow");
    }

    // 手番の途中でも、何も書き換えないHasten(対象が既に先頭)では流れない
    [Test]
    public void UpcomingOrderChanged_先頭へのHastenは流れない()
    {
        _turnManager.AdvanceTurn();

        _calculator.Hasten(_slow, _f.Characters);

        Assert.IsEmpty(_received);
    }
}
