using System.Collections.Generic;
using NUnit.Framework;
using R3;

// HpStopperReleaseNoticeStateは、複数体同時解除時にメッセージをキューで保持し、
// Viewからの完了通知(NotifyNoticeFinished)を待って1件ずつ順番にOnNoticeRequestedを発火する。
// IsPlayingは「現在何か表示中か」を表すReactivePropertyで、BattleLoop側がこれを見て次のターンへ進むかを待つ。
public class HpStopperReleaseNoticeState_Test
{
    HpStopperReleaseNoticeState _state;

    [SetUp]
    public void SetUp()
    {
        _state = new HpStopperReleaseNoticeState();
    }

    // 初期状態ではIsPlayingはfalse
    [Test]
    public void IsPlaying_初期状態はfalse()
    {
        Assert.IsFalse(_state.IsPlaying.CurrentValue);
    }

    // 表示中でない状態でRequestNoticeを呼ぶと、即座に1件目のOnNoticeRequestedが発火しIsPlayingがtrueになる
    [Test]
    public void RequestNotice_表示中でなければ即座に発火しIsPlayingがtrueになる()
    {
        var received = new List<string>();
        using var subscription = _state.OnNoticeRequested.Subscribe(m => received.Add(m));

        _state.RequestNotice("解除された！");

        CollectionAssert.AreEqual(new[] { "解除された！" }, received);
        Assert.IsTrue(_state.IsPlaying.CurrentValue);
    }

    // 表示中(1件目がまだNotifyNoticeFinishedされていない)にRequestNoticeを呼んでも、
    // 2件目はまだ発火せずキューに積まれるだけ
    [Test]
    public void RequestNotice_表示中に呼ぶと次のメッセージはまだ発火しない()
    {
        var received = new List<string>();
        _state.RequestNotice("1件目");
        using var subscription = _state.OnNoticeRequested.Subscribe(m => received.Add(m));

        _state.RequestNotice("2件目");

        CollectionAssert.IsEmpty(received, "1件目が表示中のため、2件目はまだ発火しないはず");
    }

    // NotifyNoticeFinishedを呼ぶと、キューにある次のメッセージが発火する
    [Test]
    public void NotifyNoticeFinished_キューに次があれば発火する()
    {
        _state.RequestNotice("1件目");
        _state.RequestNotice("2件目");
        var received = new List<string>();
        using var subscription = _state.OnNoticeRequested.Subscribe(m => received.Add(m));

        _state.NotifyNoticeFinished();

        CollectionAssert.AreEqual(new[] { "2件目" }, received);
        Assert.IsTrue(_state.IsPlaying.CurrentValue, "2件目の表示が始まったばかりのため、まだ表示中のはず");
    }

    // 3件同時に積まれた場合も、NotifyNoticeFinishedのたびに1件ずつ順番通りに発火する(重なって表示されない)
    [Test]
    public void NotifyNoticeFinished_複数件を順番に1件ずつ発火する()
    {
        var received = new List<string>();
        using var subscription = _state.OnNoticeRequested.Subscribe(m => received.Add(m));

        _state.RequestNotice("1件目");
        _state.RequestNotice("2件目");
        _state.RequestNotice("3件目");
        _state.NotifyNoticeFinished();
        _state.NotifyNoticeFinished();

        CollectionAssert.AreEqual(new[] { "1件目", "2件目", "3件目" }, received);
    }

    // キューが空の状態でNotifyNoticeFinishedを呼ぶと、IsPlayingがfalseに戻り以降の発火も無い
    [Test]
    public void NotifyNoticeFinished_キューが空ならIsPlayingがfalseに戻る()
    {
        _state.RequestNotice("1件目");
        var received = new List<string>();
        using var subscription = _state.OnNoticeRequested.Subscribe(m => received.Add(m));

        _state.NotifyNoticeFinished();

        Assert.IsFalse(_state.IsPlaying.CurrentValue);
        CollectionAssert.IsEmpty(received);
    }

    // 何もキューに積まれていない状態でNotifyNoticeFinishedを呼んでも例外を投げない(異常系: 呼び出し順の逆転)
    [Test]
    public void NotifyNoticeFinished_何も無い状態で呼んでも例外を投げない()
    {
        Assert.DoesNotThrow(() => _state.NotifyNoticeFinished());
        Assert.IsFalse(_state.IsPlaying.CurrentValue);
    }

    // 空文字列のメッセージも通常通りキュー・発火の対象として扱われる(境界値)
    [Test]
    public void RequestNotice_空文字列でも例外を投げず発火する()
    {
        var received = new List<string>();
        using var subscription = _state.OnNoticeRequested.Subscribe(m => received.Add(m));

        Assert.DoesNotThrow(() => _state.RequestNotice(""));

        CollectionAssert.AreEqual(new[] { "" }, received);
    }
}
