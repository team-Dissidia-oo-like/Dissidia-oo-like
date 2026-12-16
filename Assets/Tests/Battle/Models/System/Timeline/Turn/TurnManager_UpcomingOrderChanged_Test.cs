using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// 行動順遅延(TurnOrderCalculator.Delay)が起きた瞬間にターン順ストリップのアイコンを動かすための通知
// TurnManager.UpcomingOrderChanged の検証。根拠: ticket-321 の仕様
// - AdvanceTurn で今の行動者を覚え、EndTurn で忘れる。覚えている間(手番の途中)に TurnOrderCalculator.Delayed を受けたら新しい並びを1回流す
// - 並びの中身: 先頭が今の行動者(TurnOrder=1)、続けて Simulate(_characters, DefaultPreviewCount - 1) の各ノードを TurnOrder+1 で並べた合計 DefaultPreviewCount 件
// - UpcomingTurns の値と各キャラの NextTurnCount は、この通知のために書き換えない(Delay自体によるNextTurnCountの変化は除く)
// - AdvanceTurn より前、EndTurn の後に Delayed を受けたときは何も流さない。追加ターン中も行動者は覚えたまま
// フィクスチャ: 味方1(Speed15)・敵1(Speed10)、初期ゲージ0。最初の行動者は味方(fast)。
//   AdvanceTurn 直後の予測は 敵(slow)→味方(fast)→...、slow を Delay すると fast の直後に動く
public class TurnManager_UpcomingOrderChanged_Test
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

    // 手番の途中(AdvanceTurn後・EndTurn前)にDelayが書き換えると、新しい並びが1回だけ流れる
    [Test]
    public void UpcomingOrderChanged_DelayDuringTurn_EmitsOnce()
    {
        var actor = _turnManager.AdvanceTurn();
        Assert.AreSame(_fast, actor, "前提: 最初の行動者は味方(fast)");

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreEqual(1, _received.Count);
    }

    // AdvanceTurnより前(誰の手番でもない)に起きたDelayでは、何も流れない
    [Test]
    public void UpcomingOrderChanged_DelayBeforeAdvanceTurn_DoesNotEmit()
    {
        var gaugeBefore = _fast.NextTurnCount;

        _calculator.Delay(_fast, _f.Characters);

        Assert.AreNotEqual(gaugeBefore, _fast.NextTurnCount, "前提: Delayは実際に書き換えている");
        Assert.IsEmpty(_received);
    }

    // EndTurnの後(手番が終わっている)に起きたDelayでは、何も流れない
    [Test]
    public void UpcomingOrderChanged_DelayAfterEndTurn_DoesNotEmit()
    {
        var actor = _turnManager.AdvanceTurn();
        _turnManager.EndTurn(actor);
        var gaugeBefore = _slow.NextTurnCount;

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreNotEqual(gaugeBefore, _slow.NextTurnCount, "前提: Delayは実際に書き換えている");
        Assert.IsEmpty(_received);
    }

    // EndTurn、次のAdvanceTurnと進んだ次の手番の途中では、再び流れる(行動者を覚え直す)
    [Test]
    public void UpcomingOrderChanged_DelayDuringNextTurn_EmitsAgain()
    {
        var first = _turnManager.AdvanceTurn();
        _turnManager.EndTurn(first);
        _turnManager.AdvanceTurn();
        var emittedBefore = _received.Count;

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreEqual(emittedBefore + 1, _received.Count);
    }

    // 手番の途中でも、何も書き換えないDelay(対象が先読みに居ない)では流れない
    [Test]
    public void UpcomingOrderChanged_NoOpDelayDuringTurn_DoesNotEmit()
    {
        _turnManager.AdvanceTurn();
        var outsider = new CharacterStatus("x", "X", null, CharacterTeam.Enemy, 12f, 0f, 0f, 1);

        _calculator.Delay(outsider, _f.Characters);

        Assert.IsEmpty(_received);
    }

    // 手番の途中で書き換えるDelayを複数回行うと、回数分だけ流れる
    [Test]
    public void UpcomingOrderChanged_MultipleDelaysDuringTurn_EmitsPerDelay()
    {
        _turnManager.AdvanceTurn();

        _calculator.Delay(_slow, _f.Characters);
        _calculator.Delay(_slow, _f.Characters);
        _calculator.Delay(_fast, _f.Characters);

        Assert.AreEqual(3, _received.Count);
    }

    // 流れる並びの件数は DefaultPreviewCount ちょうどになる
    [Test]
    public void UpcomingOrderChanged_EmittedOrder_HasDefaultPreviewCountNodes()
    {
        _turnManager.AdvanceTurn();

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreEqual(TurnManager.DefaultPreviewCount, _received[0].Count);
    }

    // 流れる並びの先頭は今の行動者で、TurnOrderは1
    [Test]
    public void UpcomingOrderChanged_EmittedOrder_StartsWithCurrentActorAtTurnOrder1()
    {
        var actor = _turnManager.AdvanceTurn();

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreSame(actor, _received[0][0].Actor);
        Assert.AreEqual(1, _received[0][0].TurnOrder);
    }

    // 流れる並びのTurnOrderは先頭から1,2,3,...と連番になる(Simulateの結果を+1した値)
    [Test]
    public void UpcomingOrderChanged_EmittedOrder_TurnOrdersAreSequentialFrom1()
    {
        _turnManager.AdvanceTurn();

        _calculator.Delay(_slow, _f.Characters);

        var expected = Enumerable.Range(1, TurnManager.DefaultPreviewCount).ToArray();
        CollectionAssert.AreEqual(expected, _received[0].Select(n => n.TurnOrder).ToArray());
    }

    // 先頭を除く並びは、Delay後のSimulate(DefaultPreviewCount - 1)と同じキャラの順になる
    [Test]
    public void UpcomingOrderChanged_EmittedOrder_RestMatchesSimulateAfterDelay()
    {
        _turnManager.AdvanceTurn();

        _calculator.Delay(_slow, _f.Characters);

        var simulated = _calculator.Simulate(_f.Characters, TurnManager.DefaultPreviewCount - 1);
        var emittedRest = _received[0].Skip(1).Select(n => n.Actor).ToArray();
        CollectionAssert.AreEqual(simulated.Select(n => n.Actor).ToArray(), emittedRest);
    }

    // Delay前後で並びが実際に変わる具体例: 行動者(fast)の手番中にslowをDelayすると、
    // Delay前の予測(slow, fast, ...)では行動者の次がslowだったのが、Delay後の並びでは行動者の次がfast、その次がslowになる
    [Test]
    public void UpcomingOrderChanged_DelayingNextActor_ChangesOrderAsExpected()
    {
        _turnManager.AdvanceTurn();
        var beforeDelay = _calculator.Simulate(_f.Characters, TurnManager.DefaultPreviewCount - 1);
        Assert.AreSame(_slow, beforeDelay[0].Actor, "前提: Delay前、行動者の次に動くのはslow");
        Assert.AreSame(_fast, beforeDelay[1].Actor, "前提: Delay前、その次はfast");

        _calculator.Delay(_slow, _f.Characters);

        var emitted = _received[0];
        Assert.AreSame(_fast, emitted[0].Actor, "先頭は今の行動者(fast)");
        Assert.AreSame(_fast, emitted[1].Actor, "Delay後、行動者の次はfast");
        Assert.AreSame(_slow, emitted[2].Actor, "Delay後、その次がslow(slowが後ろへずれた)");
    }

    // 通知のために UpcomingTurns の値(インスタンス)を差し替えない
    [Test]
    public void UpcomingOrderChanged_DoesNotReplaceUpcomingTurns()
    {
        _turnManager.AdvanceTurn();
        var upcomingBefore = _turnManager.UpcomingTurns.CurrentValue;
        var upcomingActorsBefore = upcomingBefore.Select(n => n.Actor).ToArray();

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreSame(upcomingBefore, _turnManager.UpcomingTurns.CurrentValue);
        CollectionAssert.AreEqual(upcomingActorsBefore, _turnManager.UpcomingTurns.CurrentValue.Select(n => n.Actor).ToArray());
    }

    // 通知のために各キャラのNextTurnCountを書き換えない: Delayの対象(slow)以外のキャラ(行動者fast)のゲージは変わらない
    [Test]
    public void UpcomingOrderChanged_DoesNotChangeGaugesOtherThanDelayTarget()
    {
        _turnManager.AdvanceTurn();
        var fastGaugeBefore = _fast.NextTurnCount;

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreEqual(fastGaugeBefore, _fast.NextTurnCount);
    }

    // 通知のためにDelay対象のゲージをさらに書き換えない: 通知を受けた時点のslowのゲージと、通知後のslowのゲージが同じ
    [Test]
    public void UpcomingOrderChanged_DoesNotChangeDelayTargetGaugeBeyondDelay()
    {
        _turnManager.AdvanceTurn();
        float? slowGaugeAtEmission = null;
        using var gaugeProbe = _turnManager.UpcomingOrderChanged.Subscribe(_ => slowGaugeAtEmission = _slow.NextTurnCount);

        _calculator.Delay(_slow, _f.Characters);

        Assert.IsNotNull(slowGaugeAtEmission);
        Assert.AreEqual(slowGaugeAtEmission.Value, _slow.NextTurnCount);
    }

    // 追加ターン中(BeginExtraTurn後)も行動者は覚えたままなので、Delayで流れる。先頭は同じ行動者
    [Test]
    public void UpcomingOrderChanged_DelayDuringExtraTurn_EmitsWithSameActorAtHead()
    {
        var actor = _turnManager.AdvanceTurn();
        _turnManager.BeginExtraTurn(actor);

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreEqual(1, _received.Count);
        Assert.AreSame(actor, _received[0][0].Actor);
        Assert.AreEqual(1, _received[0][0].TurnOrder);
    }

    // 購読を解除したあとにDelayが起きても、流れない
    [Test]
    public void UpcomingOrderChanged_AfterUnsubscribe_DoesNotEmit()
    {
        _turnManager.AdvanceTurn();
        _subscription.Dispose();

        _calculator.Delay(_slow, _f.Characters);

        Assert.IsEmpty(_received);
    }

    // 購読する前のDelayは、購読後に遅れて流れてこない(過去の値を再生しない)
    [Test]
    public void UpcomingOrderChanged_LateSubscriber_DoesNotReceivePastEmission()
    {
        _turnManager.AdvanceTurn();
        _calculator.Delay(_slow, _f.Characters);
        var late = new List<IReadOnlyList<TurnNode>>();

        using var lateSubscription = _turnManager.UpcomingOrderChanged.Subscribe(late.Add);

        Assert.IsEmpty(late);
    }

    // 購読者が複数居ても、それぞれに1回ずつ同じ並びが流れる
    [Test]
    public void UpcomingOrderChanged_MultipleSubscribers_EachReceiveOnce()
    {
        _turnManager.AdvanceTurn();
        var second = new List<IReadOnlyList<TurnNode>>();
        using var secondSubscription = _turnManager.UpcomingOrderChanged.Subscribe(second.Add);

        _calculator.Delay(_slow, _f.Characters);

        Assert.AreEqual(1, _received.Count);
        Assert.AreEqual(1, second.Count);
    }
}
