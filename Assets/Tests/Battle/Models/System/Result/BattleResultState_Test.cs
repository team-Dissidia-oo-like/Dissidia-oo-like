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
}
