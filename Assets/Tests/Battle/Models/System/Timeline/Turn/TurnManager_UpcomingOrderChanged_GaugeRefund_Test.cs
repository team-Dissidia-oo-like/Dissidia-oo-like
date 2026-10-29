using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// 行動負荷が軽いアビリティでゲージが戻った瞬間に、ターン順ストリップのアイコンを動かすための通知
// TurnManager.UpcomingOrderChanged の検証(ticket-327)。行動順遅延(Delayed)と同じ扱いで GaugeRefunded を購読する。
// 根拠:
// - AdvanceTurn〜EndTurn の手番の途中に GaugeRefunded を受けたら、新しい並びを1回流す。AdvanceTurn より前・EndTurn の後は流さない
// - 並びの中身: 先頭が今の行動者(TurnOrder=1)、続けて Simulate(_characters, DefaultPreviewCount - 1) の各ノードを TurnOrder+1 で並べた合計 DefaultPreviewCount 件
// - UpcomingTurns の値と各キャラのゲージは、この通知のために書き換えない(戻し量そのものは除く)
// フィクスチャ: 味方1(_user)・敵1(_enemy)、ともにSpeed10。初期ゲージ _user=80・_enemy=0。
//   AdvanceTurn で _user が行動(ゲージ0)、_enemy のゲージは20になる。
//   通常の予測は 敵(8tick)→味方(10)→敵(18)→味方(20)...、Lightで味方に25戻ると 味方(7.5)→敵(8)→味方(17.5)→敵(18)...
public class TurnManager_UpcomingOrderChanged_GaugeRefund_Test
{
    ReductionBattleFixture _f;
    TurnManager _turnManager;
    TurnOrderCalculator _calculator;
    CharacterStatus _user;
    CharacterStatus _enemy;
    List<IReadOnlyList<TurnNode>> _received;
    System.IDisposable _subscription;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _user = _f.Players[0];
        _enemy = _f.Enemies[0];
        _user.Speed = 10f;
        _enemy.Speed = 10f;
        _user.NextTurnCount = 80f;
        _enemy.NextTurnCount = 0f;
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

    CharacterStatus StartTurn()
    {
        var actor = _turnManager.AdvanceTurn();
        Assert.AreSame(_user, actor, "前提: 最初の行動者は味方");
        return actor;
    }

    // 手番の途中(AdvanceTurn後・EndTurn前)にLightでゲージが戻ると、新しい並びが1回だけ流れる
    [Test]
    public void UpcomingOrderChanged_LightRefundDuringTurn_EmitsOnce()
    {
        StartTurn();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(1, _received.Count);
    }

    // Normalでは戻し量が0でゲージが変わらないので、手番の途中でも流れない
    [Test]
    public void UpcomingOrderChanged_NormalDuringTurn_DoesNotEmit()
    {
        StartTurn();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Normal);

        Assert.IsEmpty(_received);
    }

    // AdvanceTurnより前(誰の手番でもない)にLightで戻っても、流れない
    [Test]
    public void UpcomingOrderChanged_LightBeforeAdvanceTurn_DoesNotEmit()
    {
        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.IsEmpty(_received);
    }

    // EndTurnの後(手番が終わっている)にLightで戻っても、流れない
    [Test]
    public void UpcomingOrderChanged_LightAfterEndTurn_DoesNotEmit()
    {
        var actor = StartTurn();
        _turnManager.EndTurn(actor);

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.IsEmpty(_received);
    }

    // EndTurn、次のAdvanceTurnと進んだ次の手番の途中では、再び流れる(行動者を覚え直す)
    [Test]
    public void UpcomingOrderChanged_LightDuringNextTurn_EmitsAgain()
    {
        var first = StartTurn();
        _turnManager.EndTurn(first);
        _turnManager.AdvanceTurn();
        var emittedBefore = _received.Count;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(emittedBefore + 1, _received.Count);
    }

    // 手番の途中でLightを複数回、Normalを1回戻すと、Lightの回数分だけ流れる
    [Test]
    public void UpcomingOrderChanged_MultipleLightsDuringTurn_EmitsPerRefund()
    {
        StartTurn();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);
        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);
        _calculator.ApplyGaugeRefund(_user, ActionLoad.Normal);

        Assert.AreEqual(2, _received.Count);
    }

    // 流れる並びの件数は DefaultPreviewCount ちょうどになる
    [Test]
    public void UpcomingOrderChanged_EmittedOrder_HasDefaultPreviewCountNodes()
    {
        StartTurn();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(TurnManager.DefaultPreviewCount, _received[0].Count);
    }

    // 流れる並びの先頭は今の行動者で、TurnOrderは1
    [Test]
    public void UpcomingOrderChanged_EmittedOrder_StartsWithCurrentActorAtTurnOrder1()
    {
        var actor = StartTurn();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreSame(actor, _received[0][0].Actor);
        Assert.AreEqual(1, _received[0][0].TurnOrder);
    }

    // 流れる並びのTurnOrderは先頭から1,2,3,...と連番になる
    [Test]
    public void UpcomingOrderChanged_EmittedOrder_TurnOrdersAreSequentialFrom1()
    {
        StartTurn();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        var expected = Enumerable.Range(1, TurnManager.DefaultPreviewCount).ToArray();
        CollectionAssert.AreEqual(expected, _received[0].Select(n => n.TurnOrder).ToArray());
    }

    // 先頭を除く並びは、戻した後のSimulate(DefaultPreviewCount - 1)と同じキャラの順になる
    [Test]
    public void UpcomingOrderChanged_EmittedOrder_RestMatchesSimulateAfterRefund()
    {
        StartTurn();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        var simulated = _calculator.Simulate(_f.Characters, TurnManager.DefaultPreviewCount - 1);
        var emittedRest = _received[0].Skip(1).Select(n => n.Actor).ToArray();
        CollectionAssert.AreEqual(simulated.Select(n => n.Actor).ToArray(), emittedRest);
    }

    // 並びが実際に変わる具体例: 戻す前の予測は(敵, 味方, ...)で行動者の次は敵だったのが、
    // Lightで戻した後の並びは 今の行動者(味方), 味方, 敵, 味方, 敵, 味方 になり、使用者の次の出番が敵より前に来る
    [Test]
    public void UpcomingOrderChanged_LightRefund_MovesUserNextTurnAheadOfEnemy()
    {
        StartTurn();
        var beforeRefund = _calculator.Simulate(_f.Characters, TurnManager.DefaultPreviewCount - 1);
        Assert.AreSame(_enemy, beforeRefund[0].Actor, "前提: 戻す前、行動者の次に動くのは敵");
        Assert.AreSame(_user, beforeRefund[1].Actor, "前提: 戻す前、その次は味方");

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        CollectionAssert.AreEqual(
            new[] { _user, _user, _enemy, _user, _enemy, _user },
            _received[0].Select(n => n.Actor).ToArray());
    }

    // 通知を受けた時点で、使用者のゲージはすでに25戻っている(並びは戻した後のゲージで作られる)
    [Test]
    public void UpcomingOrderChanged_EmittedAfterGaugeIsUpdated()
    {
        StartTurn();
        float? userGaugeAtEmission = null;
        using var probe = _turnManager.UpcomingOrderChanged.Subscribe(_ => userGaugeAtEmission = _user.NextTurnCount);

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.IsNotNull(userGaugeAtEmission);
        Assert.AreEqual(25f, userGaugeAtEmission.Value, 0.001f);
    }

    // 通知のために UpcomingTurns の値(インスタンスと中身)を差し替えない
    [Test]
    public void UpcomingOrderChanged_DoesNotReplaceUpcomingTurns()
    {
        StartTurn();
        var upcomingBefore = _turnManager.UpcomingTurns.CurrentValue;
        var upcomingActorsBefore = upcomingBefore.Select(n => n.Actor).ToArray();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreSame(upcomingBefore, _turnManager.UpcomingTurns.CurrentValue);
        CollectionAssert.AreEqual(upcomingActorsBefore, _turnManager.UpcomingTurns.CurrentValue.Select(n => n.Actor).ToArray());
    }

    // 通知のために各キャラのゲージを書き換えない: 使用者は戻した25だけ、敵のゲージは変わらない
    [Test]
    public void UpcomingOrderChanged_DoesNotChangeGaugesBeyondRefund()
    {
        StartTurn();
        var userGaugeBefore = _user.NextTurnCount;
        var enemyGaugeBefore = _enemy.NextTurnCount;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(userGaugeBefore + 25f, _user.NextTurnCount, 0.001f);
        Assert.AreEqual(enemyGaugeBefore, _enemy.NextTurnCount, 0.001f);
    }

    // 購読を解除したあとにLightで戻っても、流れない
    [Test]
    public void UpcomingOrderChanged_AfterUnsubscribe_DoesNotEmit()
    {
        StartTurn();
        _subscription.Dispose();

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.IsEmpty(_received);
    }

    // 購読者が複数居ても、それぞれに1回ずつ流れる
    [Test]
    public void UpcomingOrderChanged_MultipleSubscribers_EachReceiveOnce()
    {
        StartTurn();
        var second = new List<IReadOnlyList<TurnNode>>();
        using var secondSubscription = _turnManager.UpcomingOrderChanged.Subscribe(second.Add);

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(1, _received.Count);
        Assert.AreEqual(1, second.Count);
    }

    // 追加ターン中(BeginExtraTurn後)も行動者は覚えたままなので、Lightで流れる。先頭は同じ行動者
    [Test]
    public void UpcomingOrderChanged_LightDuringExtraTurn_EmitsWithSameActorAtHead()
    {
        var actor = StartTurn();
        _turnManager.BeginExtraTurn(actor);

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(1, _received.Count);
        Assert.AreSame(actor, _received[0][0].Actor);
    }

    // 同じ手番でDelayedとGaugeRefundedが両方起きたら、2回流れる
    [Test]
    public void UpcomingOrderChanged_DelayAndLightRefundInSameTurn_EmitsTwice()
    {
        StartTurn();

        _calculator.Delay(_enemy, _f.Characters);
        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(2, _received.Count);
    }
}
