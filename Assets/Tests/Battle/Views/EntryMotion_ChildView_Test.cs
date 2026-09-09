using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

// EntryMotion_ChildViewは実際のAnimationClip(ジャンプ入場/咆哮)が本チケット時点では未作成のため、
// このテストでは「AnimatorのState名再生を呼び出す口」としての振る舞い(例外を投げないこと)を検証する。
// このSetUpではAnimatorControllerを割り当てていないため、PlayRoarAsyncはHasStateの判定により
// "Roar"ステート無しの経路(即座に完了)を通る。OnRoarEnd経由での完了(ステートが存在する経路)は
// このテストでは検証できないため対象外とする。実際のクリップ再生結果そのものもPlayModeがないと
// 検証できないため対象外とする。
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
}
