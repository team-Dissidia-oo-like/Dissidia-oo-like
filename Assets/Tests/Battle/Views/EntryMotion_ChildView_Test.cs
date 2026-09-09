using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

// EntryMotion_ChildViewは実際のAnimationClip(ジャンプ入場/咆哮)が本チケット時点では未作成のため、
// このテストでは「AnimatorのState名再生を呼び出す口」としての振る舞い(例外を投げないこと)と、
// PlayRoarAsyncが返すUniTaskがOnRoarEnd呼び出しを起点に完了するという非同期の契約のみを検証する。
// AnimatorControllerを割り当てていないAnimatorに対してPlay()を呼ぶとConsoleにWarningが出るが、
// (Animator.Playは対象StateMachineが無いことをWarningでログするだけで例外は投げない仕様のため)
// このテスト自体は失敗しない。実際のクリップ再生結果そのものはPlayModeがないと検証できないため対象外とする。
public class EntryMotion_ChildView_Test
{
    GameObject _gameObject;
    EntryMotion_ChildView _view;

    [SetUp]
    public void SetUp()
    {
        _gameObject = new GameObject("EntryMotion_ChildView");
        _gameObject.AddComponent<Animator>(); // AwakeでGetComponent<Animator>()するため、EntryMotion_ChildViewより先に追加する
        _view = _gameObject.AddComponent<EntryMotion_ChildView>();
    }

    [TearDown]
    public void TearDown()
    {
        if (_gameObject != null)
        {
            Object.DestroyImmediate(_gameObject);
        }
    }

    // PlayJumpInを呼んでも例外を投げない
    [Test]
    public void PlayJumpIn_例外を投げない()
    {
        Assert.DoesNotThrow(() => _view.PlayJumpIn());
    }

    // PlayRoarAsyncは呼び出し直後の時点ではOnRoarEndを経ておらず、Pending状態のTaskを返す
    [Test]
    public void PlayRoarAsync_呼び出し直後はPending状態のTaskを返す()
    {
        var task = _view.PlayRoarAsync();

        Assert.AreEqual(UniTaskStatus.Pending, task.Status);
    }

    // OnRoarEndを呼ぶとPlayRoarAsyncが返したTaskがSucceededになる
    [Test]
    public void OnRoarEnd_PlayRoarAsyncのTaskをSucceededにする()
    {
        var task = _view.PlayRoarAsync();

        _view.OnRoarEnd();

        Assert.AreEqual(UniTaskStatus.Succeeded, task.Status);
    }

    // PlayRoarAsyncを一度も呼んでいない状態(_roarFinishedTcsがnull)でOnRoarEndを呼んでも例外を投げない
    [Test]
    public void OnRoarEnd_PlayRoarAsync未呼び出しでも例外を投げない()
    {
        Assert.DoesNotThrow(() => _view.OnRoarEnd());
    }

    // AnimationEvent側の設定ミスなどでOnRoarEndが2回連続で呼ばれても例外を投げない(2回目はTrySetResultが無視される)
    [Test]
    public void OnRoarEnd_2回連続で呼んでも例外を投げない()
    {
        _view.PlayRoarAsync();
        _view.OnRoarEnd();

        Assert.DoesNotThrow(() => _view.OnRoarEnd());
    }

    // PlayRoarAsyncを連続2回呼んだ場合、_roarFinishedTcsが差し替わるため、
    // 古いTaskは完了しないまま(Pending)残り、その後のOnRoarEndは新しいTaskのみをSucceededにする
    [Test]
    public void PlayRoarAsync_連続で呼ぶと古いTaskは完了せず新しいTaskのみOnRoarEndで完了する()
    {
        var firstTask = _view.PlayRoarAsync();
        var secondTask = _view.PlayRoarAsync();

        _view.OnRoarEnd();

        Assert.AreEqual(UniTaskStatus.Pending, firstTask.Status);
        Assert.AreEqual(UniTaskStatus.Succeeded, secondTask.Status);
    }
}
