using System;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

// BattlePauseMenuManager.OnCursorMoved / OnConfirmed / OnCanceled を検証する。根拠: ticket-416 実装方針「Modelに足す通知」
[TestFixture]
public class BattlePauseMenuManager_SoundNotification_Test : InputTestFixture
{
    BattleInput _battleInput;
    BattlePauseState _pauseState;
    BattlePauseMenuManager _menu;
    float _timeScale;

    int _moved;
    int _confirmed;
    int _canceled;
    CompositeDisposable _subscriptions;

    public override void Setup()
    {
        base.Setup();
        _timeScale = Time.timeScale; // Pause/Resumeが書き換えるため、終わったら戻す

        _battleInput = new BattleInput();
        _pauseState = new BattlePauseState(_battleInput);
        _menu = new BattlePauseMenuManager(_pauseState, new BattleRetireService());

        ResetCounts();
        _subscriptions = new CompositeDisposable();
        _menu.OnCursorMoved.Subscribe(_ => _moved++).AddTo(_subscriptions);
        _menu.OnConfirmed.Subscribe(_ => _confirmed++).AddTo(_subscriptions);
        _menu.OnCanceled.Subscribe(_ => _canceled++).AddTo(_subscriptions);
    }

    public override void TearDown()
    {
        Time.timeScale = _timeScale;
        _subscriptions?.Dispose();
        _battleInput?.Dispose();
        base.TearDown();
    }

    // ---- OnCursorMoved ----

    // カーソルを動かすと1回流れる(上下どちらでも)
    [TestCase(-1)]
    [TestCase(1)]
    public void カーソルを動かすとOnCursorMovedが1回流れる(int delta)
    {
        _pauseState.Pause();

        _menu.MoveCursor(delta);

        Assert.AreEqual(1, _moved);
    }

    // カーソルを動かすたびに1回ずつ流れる
    [Test]
    public void 動かすたびにOnCursorMovedが1回ずつ流れる()
    {
        _pauseState.Pause();

        _menu.MoveCursor(1);
        _menu.MoveCursor(1);

        Assert.AreEqual(2, _moved);
    }

    // ポーズし直してカーソル位置が戻っても流れない
    [Test]
    public void ポーズし直して位置が戻ってもOnCursorMovedは流れない()
    {
        _pauseState.Pause();
        _menu.MoveCursor(1);
        _pauseState.Resume();
        ResetCounts();

        _pauseState.Pause();

        Assert.AreEqual(1, _menu.CursorIndex.CurrentValue, "前提: 位置が戻っていること");
        Assert.AreEqual(0, _moved);
    }

    // リタイアの確定で最終確認へ進み、カーソル位置が戻っても流れない
    [Test]
    public void 最終確認へ進んで位置が戻ってもOnCursorMovedは流れない()
    {
        _pauseState.Pause();
        _menu.MoveCursor(1);
        ResetCounts();

        _menu.Confirm();

        Assert.AreEqual(1, _menu.CursorIndex.CurrentValue, "前提: 位置が戻っていること");
        Assert.AreEqual(0, _moved);
    }

    // 最終確認をやめてカーソル位置が戻っても流れない
    [Test]
    public void 最終確認をやめて位置が戻ってもOnCursorMovedは流れない()
    {
        EnterRetireConfirm();
        _menu.MoveCursor(1);
        ResetCounts();

        _menu.Cancel();

        Assert.AreEqual(1, _menu.CursorIndex.CurrentValue, "前提: 位置が戻っていること");
        Assert.AreEqual(0, _moved);
    }

    // ---- OnConfirmed ----

    // メニューの「戻る」の確定で1回流れる
    [Test]
    public void 戻るの確定でOnConfirmedが1回流れる()
    {
        _pauseState.Pause();

        _menu.Confirm();

        Assert.AreEqual(1, _confirmed);
    }

    // メニューの「リタイア」の確定(最終確認へ進む)で1回流れる
    [Test]
    public void リタイアの確定でOnConfirmedが1回流れる()
    {
        _pauseState.Pause();
        _menu.MoveCursor(1);

        _menu.Confirm();

        Assert.AreEqual(BattlePauseMenuState.RetireConfirm, _menu.State.CurrentValue, "前提: 最終確認へ進んでいること");
        Assert.AreEqual(1, _confirmed);
    }

    // 最終確認の「戻る」の確定で1回流れる
    [Test]
    public void 最終確認の戻るの確定でOnConfirmedが1回流れる()
    {
        EnterRetireConfirm();

        _menu.Confirm();

        Assert.AreEqual(1, _confirmed);
    }

    // 最終確認の「リタイアする」の確定で1回流れる(EditModeではシーン遷移が例外になるため、それは無視する)
    [Test]
    public void リタイアするの確定でOnConfirmedが1回流れる()
    {
        EnterRetireConfirm();
        _menu.MoveCursor(1);

        try
        {
            _menu.Confirm();
        }
        catch (InvalidOperationException)
        {
        }

        Assert.AreEqual(1, _confirmed);
    }

    // ポーズの開始とカーソル移動ではOnConfirmedは流れない
    [Test]
    public void ポーズの開始とカーソル移動ではOnConfirmedは流れない()
    {
        _pauseState.Pause();
        _menu.MoveCursor(1);

        Assert.AreEqual(0, _confirmed);
    }

    // CancelではOnConfirmedは流れない
    [Test]
    public void CancelではOnConfirmedは流れない()
    {
        _pauseState.Pause();

        _menu.Cancel();

        Assert.AreEqual(0, _confirmed);
    }

    // ---- OnCanceled ----

    // メニューでのCancel(戦闘へ戻る)で1回流れる
    [Test]
    public void メニューでのCancelでOnCanceledが1回流れる()
    {
        _pauseState.Pause();

        _menu.Cancel();

        Assert.AreEqual(1, _canceled);
    }

    // 最終確認でのCancel(メニューへ戻る)で1回流れる
    [Test]
    public void 最終確認でのCancelでOnCanceledが1回流れる()
    {
        EnterRetireConfirm();

        _menu.Cancel();

        Assert.AreEqual(1, _canceled);
    }

    // 「戻る」の確定ではOnCanceledは流れない
    [Test]
    public void 戻るの確定ではOnCanceledは流れない()
    {
        _pauseState.Pause();

        _menu.Confirm();

        Assert.AreEqual(0, _canceled);
    }

    // ポーズの開始とカーソル移動ではOnCanceledは流れない
    [Test]
    public void ポーズの開始とカーソル移動ではOnCanceledは流れない()
    {
        _pauseState.Pause();
        _menu.MoveCursor(1);

        Assert.AreEqual(0, _canceled);
    }

    void EnterRetireConfirm()
    {
        _pauseState.Pause();
        _menu.MoveCursor(1);
        _menu.Confirm();
        Assert.AreEqual(BattlePauseMenuState.RetireConfirm, _menu.State.CurrentValue, "前提: 最終確認へ進んでいること");
        ResetCounts();
    }

    void ResetCounts()
    {
        _moved = 0;
        _confirmed = 0;
        _canceled = 0;
    }
}
