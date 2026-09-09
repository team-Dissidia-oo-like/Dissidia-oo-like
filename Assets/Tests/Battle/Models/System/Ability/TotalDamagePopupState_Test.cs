using System.Collections.Generic;
using NUnit.Framework;
using R3;

public class TotalDamagePopupState_Test
{
    // 構築直後はIsVisible.CurrentValueがfalse(未表示)であることを検証する
    [Test]
    public void Constructor_InitialIsVisibleIsFalse()
    {
        var state = new TotalDamagePopupState();

        Assert.IsFalse(state.IsVisible.CurrentValue);
    }

    // NotifySpawnedを1回呼ぶとIsVisibleがtrueになることを検証する
    [Test]
    public void NotifySpawned_Once_MakesIsVisibleTrue()
    {
        var state = new TotalDamagePopupState();

        state.NotifySpawned();

        Assert.IsTrue(state.IsVisible.CurrentValue);
    }

    // 全体攻撃時など複数件同時生成された場合、NotifySpawnedを複数回呼んでもtrueのままであることを検証する
    [Test]
    public void NotifySpawned_MultipleTimes_StaysTrue()
    {
        var state = new TotalDamagePopupState();

        state.NotifySpawned();
        state.NotifySpawned();
        state.NotifySpawned();

        Assert.IsTrue(state.IsVisible.CurrentValue);
    }

    // NotifySpawnedとNotifyDisappearedを同数(1件ずつ)呼ぶとIsVisibleがfalseに戻ることを検証する
    [Test]
    public void NotifyDisappeared_SameCountAsSpawned_MakesIsVisibleFalse()
    {
        var state = new TotalDamagePopupState();
        state.NotifySpawned();

        state.NotifyDisappeared();

        Assert.IsFalse(state.IsVisible.CurrentValue);
    }

    // 2件同時生成(NotifySpawned x2)に対しNotifyDisappearedが1件分しか呼ばれていない間は、
    // まだ表示中の件数が残っているためIsVisibleがtrueのままであることを検証する
    [Test]
    public void NotifyDisappeared_FewerThanSpawnCount_StaysTrue()
    {
        var state = new TotalDamagePopupState();
        state.NotifySpawned();
        state.NotifySpawned();

        state.NotifyDisappeared();

        Assert.IsTrue(state.IsVisible.CurrentValue);
    }

    // 2件同時生成(NotifySpawned x2)に対しNotifyDisappearedも2回呼ばれると、
    // 全件消滅したものとしてIsVisibleがfalseになることを検証する
    [Test]
    public void NotifyDisappeared_SameCountAsMultipleSpawned_MakesIsVisibleFalse()
    {
        var state = new TotalDamagePopupState();
        state.NotifySpawned();
        state.NotifySpawned();

        state.NotifyDisappeared();
        state.NotifyDisappeared();

        Assert.IsFalse(state.IsVisible.CurrentValue);
    }

    // NotifySpawnedを一度も呼んでいない状態でNotifyDisappearedを呼んでも例外を投げず、
    // IsVisibleはfalseのままであることを検証する(内部カウントの0クランプ)
    [Test]
    public void NotifyDisappeared_WithoutAnySpawn_DoesNotThrowAndStaysFalse()
    {
        var state = new TotalDamagePopupState();

        Assert.DoesNotThrow(() => state.NotifyDisappeared());
        Assert.IsFalse(state.IsVisible.CurrentValue);
    }

    // NotifyDisappearedをNotifySpawnedより多く呼んでも内部カウントが負値のまま残らず0にクランプされることを検証する。
    // クランプされていない場合、この後の1回のNotifySpawnedだけではtrueに戻らずfalseのままになってしまう
    [Test]
    public void NotifyDisappeared_MoreThanSpawnCount_ClampsCountToZero()
    {
        var state = new TotalDamagePopupState();
        state.NotifySpawned();
        state.NotifyDisappeared();
        state.NotifyDisappeared(); // Spawn済み件数(1件)を超えて呼ぶ

        state.NotifySpawned();

        Assert.IsTrue(state.IsVisible.CurrentValue);
    }

    // Subscribe済みの購読者に対し、NotifySpawnedによるfalse→trueの変化が通知されることを検証する
    [Test]
    public void NotifySpawned_NotifiesExistingSubscriberWithNewValue()
    {
        var state = new TotalDamagePopupState();
        var received = new List<bool>();
        using var subscription = state.IsVisible.Subscribe(value => received.Add(value));

        state.NotifySpawned();

        Assert.AreEqual(2, received.Count); // 購読直後の初期値通知(false) + NotifySpawned後の通知(true)
        Assert.IsFalse(received[0]);
        Assert.IsTrue(received[1]);
    }

    // 既にtrueの状態でさらにNotifySpawnedを呼んでも値が変化しないため、
    // 購読者への追加の通知は発生しないことを検証する(ReactivePropertyの重複値抑制)
    [Test]
    public void NotifySpawned_WhenAlreadyTrue_DoesNotNotifySubscriberAgain()
    {
        var state = new TotalDamagePopupState();
        state.NotifySpawned();
        var received = new List<bool>();
        using var subscription = state.IsVisible.Subscribe(value => received.Add(value));

        state.NotifySpawned();

        Assert.AreEqual(1, received.Count); // 購読直後の初期値通知(true)のみで、2回目のNotifySpawnedによる追加通知は無い
        Assert.IsTrue(received[0]);
    }

    // Subscribe済みの購読者に対し、NotifyDisappearedによるtrue→falseの変化が通知されることを検証する
    [Test]
    public void NotifyDisappeared_NotifiesExistingSubscriberWithNewValue()
    {
        var state = new TotalDamagePopupState();
        state.NotifySpawned();
        var received = new List<bool>();
        using var subscription = state.IsVisible.Subscribe(value => received.Add(value));

        state.NotifyDisappeared();

        Assert.AreEqual(2, received.Count); // 購読直後の初期値通知(true) + NotifyDisappeared後の通知(false)
        Assert.IsTrue(received[0]);
        Assert.IsFalse(received[1]);
    }
}
