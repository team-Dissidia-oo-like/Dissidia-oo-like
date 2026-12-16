using System.Collections.Generic;
using NUnit.Framework;
using R3;

// AbilityExecutor.Execute が、行動負荷が軽いアビリティのゲージの戻しを TurnOrderCalculator.ApplyGaugeRefund 経由で行い、
// 手番の途中ならターン順ストリップへ並びの変化(TurnManager.UpcomingOrderChanged)が流れることの検証(ticket-327)。
// ゲージの増減そのものは AbilityExecutor_ActionLoad_Test が検証済みのため、ここでは通知とnullの場合に絞る。
// フィクスチャ: 味方1(_user)・敵1(_enemy)、ともにSpeed10。初期ゲージ _user=80・_enemy=0(AdvanceTurnで _user が行動してゲージ0になる)
public class AbilityExecutor_GaugeRefundNotification_Test
{
    ReductionBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _user;
    CharacterStatus _enemy;
    List<IReadOnlyList<TurnNode>> _received;
    System.IDisposable _subscription;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _state = new AbilityMotionState();
        _user = _f.Players[0];
        _enemy = _f.Enemies[0];
        _user.Speed = 10f;
        _enemy.Speed = 10f;
        _user.NextTurnCount = 80f;
        _enemy.NextTurnCount = 0f;
        _received = new List<IReadOnlyList<TurnNode>>();
        _subscription = _f.TurnManager.UpcomingOrderChanged.Subscribe(_received.Add);
    }

    [TearDown]
    public void TearDown()
    {
        _subscription.Dispose();
        _f.Dispose();
    }

    AbilityDataAsset CreateAbility(ActionLoad load)
    {
        var ability = _f.CreateAbility(AbilityTarget.Single, 1f);
        ability.ActionLoad = load;
        return ability;
    }

    // Lightのアビリティを手番の途中で使うと、UpcomingOrderChangedが1回流れ、使用者のゲージが25増える
    [Test]
    public void Execute_LightDuringTurn_EmitsUpcomingOrderChangedOnceAndAddsGauge()
    {
        _f.TurnManager.AdvanceTurn();
        var gaugeBefore = _user.NextTurnCount;

        _f.Execute(CreateAbility(ActionLoad.Light), _user, _state, _enemy);

        Assert.AreEqual(1, _received.Count);
        Assert.AreEqual(gaugeBefore + 25f, _user.NextTurnCount, 0.001f);
    }

    // Normalのアビリティを手番の途中で使っても、UpcomingOrderChangedは流れず、ゲージも変わらない
    [Test]
    public void Execute_NormalDuringTurn_DoesNotEmitAndKeepsGauge()
    {
        _f.TurnManager.AdvanceTurn();
        var gaugeBefore = _user.NextTurnCount;

        _f.Execute(CreateAbility(ActionLoad.Normal), _user, _state, _enemy);

        Assert.IsEmpty(_received);
        Assert.AreEqual(gaugeBefore, _user.NextTurnCount, 0.001f);
    }

    // 流れた並びは先頭が使用者(今の行動者)で、使用者の次の出番が戻した分だけ前に来ている(敵より先に動く)
    [Test]
    public void Execute_LightDuringTurn_EmittedOrderReflectsRefund()
    {
        _f.TurnManager.AdvanceTurn();

        _f.Execute(CreateAbility(ActionLoad.Light), _user, _state, _enemy);

        var emitted = _received[0];
        Assert.AreSame(_user, emitted[0].Actor);
        Assert.AreSame(_user, emitted[1].Actor, "戻した後、使用者の次の出番が敵より前に来る");
        Assert.AreSame(_enemy, emitted[2].Actor);
    }

    // AdvanceTurnより前(手番の途中でない)にLightを使っても、UpcomingOrderChangedは流れないがゲージは増える
    [Test]
    public void Execute_LightBeforeAdvanceTurn_DoesNotEmitButAddsGauge()
    {
        var gaugeBefore = _user.NextTurnCount;

        _f.Execute(CreateAbility(ActionLoad.Light), _user, _state, _enemy);

        Assert.IsEmpty(_received);
        Assert.AreEqual(gaugeBefore + 25f, _user.NextTurnCount, 0.001f);
    }

    // EndTurnの後にLightを使っても、UpcomingOrderChangedは流れない
    [Test]
    public void Execute_LightAfterEndTurn_DoesNotEmit()
    {
        var actor = _f.TurnManager.AdvanceTurn();
        _f.TurnManager.EndTurn(actor);

        _f.Execute(CreateAbility(ActionLoad.Light), _user, _state, _enemy);

        Assert.IsEmpty(_received);
    }

    // Lightを手番の途中で2回使うと、2回流れて、ゲージも2回ぶん(50)増える
    [Test]
    public void Execute_LightTwiceDuringTurn_EmitsTwice()
    {
        _f.TurnManager.AdvanceTurn();
        var gaugeBefore = _user.NextTurnCount;
        var ability = CreateAbility(ActionLoad.Light);

        _f.Execute(ability, _user, _state, _enemy);
        _f.Execute(ability, _user, _state, _enemy);

        Assert.AreEqual(2, _received.Count);
        Assert.AreEqual(gaugeBefore + 50f, _user.NextTurnCount, 0.001f);
    }

    // turnOrderCalculatorがnullでも、Lightのゲージは直接足されて25増え、例外にならず、何も流れない
    [Test]
    public void Execute_NullTurnOrderCalculator_LightAddsGaugeWithoutThrowingOrEmitting()
    {
        _f.TurnManager.AdvanceTurn();
        var gaugeBefore = _user.NextTurnCount;
        var ability = CreateAbility(ActionLoad.Light);

        Assert.DoesNotThrow(() => AbilityExecutor.Execute(
            ability, _user, _f.Characters, _f.Manager, _f.SpecialParameterManager, null, _state, _enemy));

        Assert.AreEqual(gaugeBefore + 25f, _user.NextTurnCount, 0.001f);
        Assert.IsEmpty(_received);
    }

    // turnOrderCalculatorがnullのとき、Normalではゲージは変わらず、例外にもならない
    [Test]
    public void Execute_NullTurnOrderCalculator_NormalKeepsGauge()
    {
        _f.TurnManager.AdvanceTurn();
        var gaugeBefore = _user.NextTurnCount;
        var ability = CreateAbility(ActionLoad.Normal);

        Assert.DoesNotThrow(() => AbilityExecutor.Execute(
            ability, _user, _f.Characters, _f.Manager, _f.SpecialParameterManager, null, _state, _enemy));

        Assert.AreEqual(gaugeBefore, _user.NextTurnCount, 0.001f);
    }
}
