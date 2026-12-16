using System.Collections.Generic;
using NUnit.Framework;
using R3;

public class BattleResultState_Test
{
    // 構築直後はResult.CurrentValueがnull(未確定)であることを検証する
    [Test]
    public void Constructor_InitialResultIsNull()
    {
        var state = new BattleResultState();

        Assert.IsNull(state.Result.CurrentValue);
    }

    // Notify(PlayerVictory)を呼ぶとResult.CurrentValueがPlayerVictoryに切り替わることを検証する
    [Test]
    public void Notify_PlayerVictory_UpdatesResultToPlayerVictory()
    {
        var state = new BattleResultState();

        state.Notify(BattleResult.PlayerVictory);

        Assert.AreEqual(BattleResult.PlayerVictory, state.Result.CurrentValue);
    }

    // Notify(EnemyVictory)を呼ぶとResult.CurrentValueがEnemyVictoryに切り替わることを検証する
    [Test]
    public void Notify_EnemyVictory_UpdatesResultToEnemyVictory()
    {
        var state = new BattleResultState();

        state.Notify(BattleResult.EnemyVictory);

        Assert.AreEqual(BattleResult.EnemyVictory, state.Result.CurrentValue);
    }

    // Notify呼び出し前から購読している側にも、Notifyで渡した値がそのまま通知されることを検証する
    [Test]
    public void Notify_NotifiesExistingSubscriberWithNewValue()
    {
        var state = new BattleResultState();
        var received = new List<BattleResult?>();
        using var subscription = state.Result.Subscribe(value => received.Add(value));

        state.Notify(BattleResult.PlayerVictory);

        Assert.AreEqual(2, received.Count); // 購読直後の初期値通知(null) + Notify後の通知
        Assert.IsNull(received[0]);
        Assert.AreEqual(BattleResult.PlayerVictory, received[1]);
    }

    // 構築直後はIsPresentationComplete.CurrentValueがfalse(演出未完了)であることを検証する
    [Test]
    public void Constructor_InitialIsPresentationCompleteIsFalse()
    {
        var state = new BattleResultState();

        Assert.IsFalse(state.IsPresentationComplete.CurrentValue);
    }

    // NotifyPresentationComplete()を呼ぶとIsPresentationComplete.CurrentValueがtrueに切り替わることを検証する
    [Test]
    public void NotifyPresentationComplete_UpdatesIsPresentationCompleteToTrue()
    {
        var state = new BattleResultState();

        state.NotifyPresentationComplete();

        Assert.IsTrue(state.IsPresentationComplete.CurrentValue);
    }

    // NotifyPresentationComplete()を2回呼んでも例外を投げず、trueのままであることを検証する(同一値への冪等な遷移)
    [Test]
    public void NotifyPresentationComplete_CalledTwice_StaysTrueWithoutThrowing()
    {
        var state = new BattleResultState();
        state.NotifyPresentationComplete();

        Assert.That(() => state.NotifyPresentationComplete(), Throws.Nothing);
        Assert.IsTrue(state.IsPresentationComplete.CurrentValue);
    }

    // NotifyPresentationComplete呼び出し前から購読している側にも、trueへの変化がそのまま通知されることを検証する
    [Test]
    public void NotifyPresentationComplete_NotifiesExistingSubscriberWithNewValue()
    {
        var state = new BattleResultState();
        var received = new List<bool>();
        using var subscription = state.IsPresentationComplete.Subscribe(value => received.Add(value));

        state.NotifyPresentationComplete();

        Assert.AreEqual(2, received.Count); // 購読直後の初期値通知(false) + Notify後の通知
        Assert.IsFalse(received[0]);
        Assert.IsTrue(received[1]);
    }

    // Resultが未確定(null)のままでもNotifyPresentationComplete()は独立して機能し、IsPresentationCompleteがtrueになることを検証する
    [Test]
    public void NotifyPresentationComplete_WithoutNotifyingResult_StillUpdatesIsPresentationComplete()
    {
        var state = new BattleResultState();

        state.NotifyPresentationComplete();

        Assert.IsTrue(state.IsPresentationComplete.CurrentValue);
        Assert.IsNull(state.Result.CurrentValue);
    }

    // Notify()を呼んでもIsPresentationCompleteはfalseのまま変化しないことを検証する(2つのプロパティが独立していること)
    [Test]
    public void Notify_DoesNotAffectIsPresentationComplete()
    {
        var state = new BattleResultState();

        state.Notify(BattleResult.PlayerVictory);

        Assert.IsFalse(state.IsPresentationComplete.CurrentValue);
    }
}
