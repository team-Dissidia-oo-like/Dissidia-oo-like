using System.Collections.Generic;
using NUnit.Framework;
using R3;

public class BattleResult_ViewModel_Test
{
    // 構築直後のResult.CurrentValueがBattleResultState側の初期値(未確定=null)とそのまま一致するかを検証する
    [Test]
    public void Constructor_InitialResultMatchesBattleResultState()
    {
        var state = new BattleResultState();

        var viewModel = new BattleResult_ViewModel(state);

        Assert.IsNull(viewModel.Result.CurrentValue);
    }

    // BattleResultState.Notify(PlayerVictory)で更新された値が、ViewModel経由の購読者にもそのまま通知されることを検証する
    [Test]
    public void Result_Subscriber_ReceivesPlayerVictoryAfterStateNotify()
    {
        var state = new BattleResultState();
        var viewModel = new BattleResult_ViewModel(state);
        var received = new List<BattleResult?>();
        using var subscription = viewModel.Result.Subscribe(value => received.Add(value));

        state.Notify(BattleResult.PlayerVictory);

        Assert.AreEqual(2, received.Count); // 購読直後の初期値通知(null) + Notify後の通知
        Assert.IsNull(received[0]);
        Assert.AreEqual(BattleResult.PlayerVictory, received[1]);
    }

    // BattleResultState.Notify(EnemyVictory)で更新された値が、ViewModel経由の購読者にもそのまま通知されることを検証する
    [Test]
    public void Result_Subscriber_ReceivesEnemyVictoryAfterStateNotify()
    {
        var state = new BattleResultState();
        var viewModel = new BattleResult_ViewModel(state);
        var received = new List<BattleResult?>();
        using var subscription = viewModel.Result.Subscribe(value => received.Add(value));

        state.Notify(BattleResult.EnemyVictory);

        Assert.AreEqual(2, received.Count);
        Assert.IsNull(received[0]);
        Assert.AreEqual(BattleResult.EnemyVictory, received[1]);
    }

    // NotifyPresentationComplete()を呼ぶと、注入されたBattleResultState.IsPresentationCompleteがtrueに切り替わる(中継されている)ことを検証する
    [Test]
    public void NotifyPresentationComplete_RelaysToBattleResultState()
    {
        var state = new BattleResultState();
        var viewModel = new BattleResult_ViewModel(state);

        viewModel.NotifyPresentationComplete();

        Assert.IsTrue(state.IsPresentationComplete.CurrentValue);
    }

    // Resultが未確定(Notify未呼び出し)の状態でNotifyPresentationComplete()を呼んでも、
    // 例外を投げずBattleResultState.IsPresentationCompleteは独立してtrueになることを検証する(呼び出し順序への非依存)
    [Test]
    public void NotifyPresentationComplete_BeforeResultDetermined_StillUpdatesState()
    {
        var state = new BattleResultState();
        var viewModel = new BattleResult_ViewModel(state);

        Assert.That(() => viewModel.NotifyPresentationComplete(), Throws.Nothing);
        Assert.IsTrue(state.IsPresentationComplete.CurrentValue);
        Assert.IsNull(viewModel.Result.CurrentValue);
    }
}
