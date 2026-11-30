using System;
using NUnit.Framework;
using R3;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

// BattleResultManager.OnConfirmed を検証する。根拠: ticket-416 実装方針「Modelに足す通知」
[TestFixture]
public class BattleResultManager_OnConfirmed_Test : InputTestFixture
{
    Keyboard _keyboard;
    BattleInput _battleInput;
    BattleResultState _resultState;
    BattleResultManager _resultManager;
    IDisposable _subscription;
    int _confirmed;

    public override void Setup()
    {
        base.Setup();
        _keyboard = InputSystem.AddDevice<Keyboard>();
        _battleInput = new BattleInput();
        _resultState = new BattleResultState();
        _resultManager = new BattleResultManager(_battleInput, _resultState, new BattleResultService());
        _confirmed = 0;
        _subscription = _resultManager.OnConfirmed.Subscribe(_ => _confirmed++);
    }

    public override void TearDown()
    {
        LogAssert.ignoreFailingMessages = false;
        _subscription?.Dispose();
        _battleInput?.Dispose();
        base.TearDown();
    }

    // 勝敗が確定し演出も終わっていれば、Enterで1回流れる(EditModeではシーン遷移が例外になるため、そのログは無視する)
    [Test]
    public void 勝敗の確定と演出の完了後はEnterで1回流れる()
    {
        LogAssert.ignoreFailingMessages = true;
        _resultState.Notify(BattleResult.PlayerVictory);
        _resultState.NotifyPresentationComplete();

        Press(_keyboard.enterKey);

        Assert.AreEqual(1, _confirmed);
    }

    // 勝敗が確定していなければ、Enterを押しても流れない
    [Test]
    public void 勝敗の確定前は流れない()
    {
        Press(_keyboard.enterKey);

        Assert.AreEqual(0, _confirmed);
    }

    // 勝敗が確定していても演出の再生中は、Enterを押しても流れない
    [Test]
    public void 演出の再生中は流れない()
    {
        _resultState.Notify(BattleResult.PlayerVictory);

        Press(_keyboard.enterKey);

        Assert.AreEqual(0, _confirmed);
    }

    // 演出の完了だけが通知されていても、勝敗が確定していなければ流れない
    [Test]
    public void 勝敗の確定前は演出の完了だけでは流れない()
    {
        _resultState.NotifyPresentationComplete();

        Press(_keyboard.enterKey);

        Assert.AreEqual(0, _confirmed);
    }

    // 勝敗の確定と演出の完了だけでは(入力が無ければ)流れない
    [Test]
    public void 入力が無ければ流れない()
    {
        _resultState.Notify(BattleResult.PlayerVictory);
        _resultState.NotifyPresentationComplete();

        Assert.AreEqual(0, _confirmed);
    }
}
