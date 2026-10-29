using System.Collections.Generic;
using NUnit.Framework;

// 行動負荷が軽いアビリティを使ってゲージが戻ったとき、行動順が変わったことを知らせる通知
// TurnOrderCalculator.ApplyGaugeRefund / GaugeRefunded の検証(ticket-327)。
// 根拠: ApplyGaugeRefund は GaugeRefund(load) が0より大きいときだけ user.NextTurnCount に足し、その直後に GaugeRefunded を1回発火する。
//   戻し量0(Normal)では何もせず発火もしない。Simulate / Advance / Delay では GaugeRefunded は発火しない
public class TurnOrderCalculator_GaugeRefund_Test
{
    CharacterStatus _user;
    CharacterStatus _other;
    List<CharacterStatus> _characters;
    TurnOrderCalculator _calculator;
    int _raisedCount;

    [SetUp]
    public void SetUp()
    {
        _user = new CharacterStatus("user", "User", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        _other = new CharacterStatus("other", "Other", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        _characters = new List<CharacterStatus> { _user, _other };
        _calculator = new TurnOrderCalculator();
        _raisedCount = 0;
    }

    // Lightを戻すと、使用者のゲージが25増える
    [Test]
    public void ApplyGaugeRefund_Light_AddsRefundToUserGauge()
    {
        _user.NextTurnCount = 10f;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(35f, _user.NextTurnCount, 0.001f);
    }

    // Lightを戻すと、GaugeRefundedが1回だけ発火する
    [Test]
    public void ApplyGaugeRefund_Light_RaisesGaugeRefundedOnce()
    {
        _calculator.GaugeRefunded += () => _raisedCount++;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(1, _raisedCount);
    }

    // Normalでは戻し量が0なので、ゲージは変わらない
    [Test]
    public void ApplyGaugeRefund_Normal_DoesNotChangeGauge()
    {
        _user.NextTurnCount = 10f;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Normal);

        Assert.AreEqual(10f, _user.NextTurnCount, 0.001f);
    }

    // Normalでは何も変えないので、GaugeRefundedは発火しない
    [Test]
    public void ApplyGaugeRefund_Normal_DoesNotRaiseGaugeRefunded()
    {
        _calculator.GaugeRefunded += () => _raisedCount++;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Normal);

        Assert.AreEqual(0, _raisedCount);
    }

    // 発火は「直後」: 購読者が呼ばれた時点で、使用者のゲージはすでに25増えている
    [Test]
    public void ApplyGaugeRefund_Light_RaisesAfterGaugeIsUpdated()
    {
        _user.NextTurnCount = 10f;
        float? gaugeSeenInHandler = null;
        _calculator.GaugeRefunded += () => gaugeSeenInHandler = _user.NextTurnCount;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.IsNotNull(gaugeSeenInHandler);
        Assert.AreEqual(35f, gaugeSeenInHandler.Value, 0.001f);
    }

    // Lightを複数回戻すと、回数分だけ発火し、ゲージも回数分(25 x 3)増える
    [Test]
    public void ApplyGaugeRefund_LightMultipleTimes_RaisesPerCallAndAccumulates()
    {
        _user.NextTurnCount = 0f;
        _calculator.GaugeRefunded += () => _raisedCount++;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);
        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);
        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(3, _raisedCount);
        Assert.AreEqual(75f, _user.NextTurnCount, 0.001f);
    }

    // LightとNormalを順に戻すと、Lightの1回ぶんだけ発火し、ゲージも25だけ増える
    [Test]
    public void ApplyGaugeRefund_LightThenNormal_RaisesOnlyForLight()
    {
        _user.NextTurnCount = 0f;
        _calculator.GaugeRefunded += () => _raisedCount++;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);
        _calculator.ApplyGaugeRefund(_user, ActionLoad.Normal);

        Assert.AreEqual(1, _raisedCount);
        Assert.AreEqual(25f, _user.NextTurnCount, 0.001f);
    }

    // 購読を解除したあとにLightを戻しても、解除した購読者は呼ばれない(ゲージは増える)
    [Test]
    public void ApplyGaugeRefund_AfterUnsubscribe_DoesNotRaise()
    {
        void Handler() => _raisedCount++;
        _calculator.GaugeRefunded += Handler;
        _calculator.GaugeRefunded -= Handler;
        _user.NextTurnCount = 0f;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(0, _raisedCount);
        Assert.AreEqual(25f, _user.NextTurnCount, 0.001f);
    }

    // 購読者が複数居ても、それぞれに1回ずつ発火する
    [Test]
    public void ApplyGaugeRefund_MultipleSubscribers_EachRaisedOnce()
    {
        var second = 0;
        _calculator.GaugeRefunded += () => _raisedCount++;
        _calculator.GaugeRefunded += () => second++;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(1, _raisedCount);
        Assert.AreEqual(1, second);
    }

    // 購読者が居なくても、Lightを戻して例外にならず、ゲージは増える
    [Test]
    public void ApplyGaugeRefund_NoSubscriber_DoesNotThrowAndAddsGauge()
    {
        _user.NextTurnCount = 0f;

        Assert.DoesNotThrow(() => _calculator.ApplyGaugeRefund(_user, ActionLoad.Light));

        Assert.AreEqual(25f, _user.NextTurnCount, 0.001f);
    }

    // 戻すのは使用者のゲージだけで、他のキャラのゲージは変わらない
    [Test]
    public void ApplyGaugeRefund_Light_DoesNotChangeOtherCharacterGauge()
    {
        _other.NextTurnCount = 30f;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(30f, _other.NextTurnCount, 0.001f);
    }

    // 使用者のゲージが負でも、25を足すだけでクランプせず、通常どおり発火する
    [Test]
    public void ApplyGaugeRefund_Light_NegativeGauge_AddsWithoutClampAndRaises()
    {
        _user.NextTurnCount = -50f;
        _calculator.GaugeRefunded += () => _raisedCount++;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(-25f, _user.NextTurnCount, 0.001f);
        Assert.AreEqual(1, _raisedCount);
    }

    // ---- 他の操作では発火しない ----

    // Simulateでは発火しない
    [Test]
    public void Simulate_DoesNotRaiseGaugeRefunded()
    {
        _calculator.GaugeRefunded += () => _raisedCount++;

        _calculator.Simulate(_characters, 4);

        Assert.AreEqual(0, _raisedCount);
    }

    // Advanceでは発火しない
    [Test]
    public void Advance_DoesNotRaiseGaugeRefunded()
    {
        _calculator.GaugeRefunded += () => _raisedCount++;

        _calculator.Advance(_characters);

        Assert.AreEqual(0, _raisedCount);
    }

    // Delayがゲージを書き換えても、GaugeRefundedは発火しない(発火するのはDelayed)
    [Test]
    public void Delay_DoesNotRaiseGaugeRefunded()
    {
        var delayedCount = 0;
        _calculator.GaugeRefunded += () => _raisedCount++;
        _calculator.Delayed += () => delayedCount++;

        _calculator.Delay(_user, _characters);

        Assert.AreEqual(1, delayedCount, "前提: Delayは実際に書き換えてDelayedを発火している");
        Assert.AreEqual(0, _raisedCount);
    }

    // ApplyGaugeRefundではDelayedは発火しない(2つの通知は別物)
    [Test]
    public void ApplyGaugeRefund_Light_DoesNotRaiseDelayed()
    {
        var delayedCount = 0;
        _calculator.Delayed += () => delayedCount++;

        _calculator.ApplyGaugeRefund(_user, ActionLoad.Light);

        Assert.AreEqual(0, delayedCount);
    }
}
