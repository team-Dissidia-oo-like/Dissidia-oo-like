using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;

// EntryMotion_ChildViewは実際のAnimationClip(ジャンプ入場/咆哮)が本チケット時点では未作成のため、
// このテストでは「AnimatorのState名再生を呼び出す口」としての振る舞い(例外を投げないこと)を検証する。
// このSetUpではAnimatorControllerを割り当てていないため、PlayRoarAsyncはHasStateの判定により
// "Roar"ステート無しの経路(即座に完了)を通る。
// "Roar"ステートが存在する経路は、UnityEditor.Animations.AnimatorControllerをテスト内でインメモリ生成し
// (アセットファイルを作らずnew AnimatorController()で生成可能。Tests.asmdefはincludePlatforms:Editorのため
// UnityEditor名前空間を参照できる)、そのテストメソッド内だけでAnimatorに割り当てて検証する
// (共通SetUpの_gameObjectはAnimatorController未割り当てのため流用できない。後述の
// "Roarステートが存在する場合"のテストを参照)。実際のクリップ再生結果そのものはPlayModeがないと
// 検証できないため引き続き対象外とする。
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

    // "Roar"ステートがAnimatorに存在しない場合、PlayRoarAsyncはOnRoarEndを待たずに呼び出し直後からSucceededになる
    // (このSetUpはAnimatorControllerを割り当てていないため、HasStateは常にfalseを返す)
    [Test]
    public void PlayRoarAsync_Roarステートが存在しない場合は呼び出し直後にSucceededになる()
    {
        var task = _view.PlayRoarAsync();

        Assert.AreEqual(UniTaskStatus.Succeeded, task.Status);
    }

    // "Roar"ステートを持つAnimatorControllerを割り当てた場合、PlayRoarAsyncは呼び出し直後はまだPendingのまま
    // (OnRoarEndを待つ)。共通SetUpの_gameObjectはAnimatorController未割り当てのため流用できず、
    // このテスト専用のGameObject/AnimatorControllerをインメモリ生成する(アセットファイルには保存しないため
    // finally内でのDestroyImmediateのみで後始末が完結する)。
    [Test]
    public void PlayRoarAsync_Roarステートが存在する場合は呼び出し直後はPending()
    {
        var controller = CreateAnimatorControllerWithRoarState();
        var gameObject = new GameObject("EntryMotion_ChildView_RoarState");
        try
        {
            var animator = gameObject.AddComponent<Animator>(); // AwakeでGetComponent<Animator>()するため、EntryMotion_ChildViewより先に追加する
            animator.runtimeAnimatorController = controller;
            var view = gameObject.AddComponent<EntryMotion_ChildView>();

            var task = view.PlayRoarAsync();

            Assert.AreEqual(UniTaskStatus.Pending, task.Status);
        }
        finally
        {
            Object.DestroyImmediate(gameObject);
            Object.DestroyImmediate(controller);
        }
    }

    // "Roar"ステートを持つAnimatorControllerを割り当てた場合、OnRoarEndを呼んだ後にSucceededになる
    [Test]
    public void PlayRoarAsync_Roarステートが存在する場合はOnRoarEndを呼んだ後にSucceededになる()
    {
        var controller = CreateAnimatorControllerWithRoarState();
        var gameObject = new GameObject("EntryMotion_ChildView_RoarState");
        try
        {
            var animator = gameObject.AddComponent<Animator>(); // AwakeでGetComponent<Animator>()するため、EntryMotion_ChildViewより先に追加する
            animator.runtimeAnimatorController = controller;
            var view = gameObject.AddComponent<EntryMotion_ChildView>();

            var task = view.PlayRoarAsync();
            view.OnRoarEnd();

            Assert.AreEqual(UniTaskStatus.Succeeded, task.Status);
        }
        finally
        {
            Object.DestroyImmediate(gameObject);
            Object.DestroyImmediate(controller);
        }
    }

    // "Roar"ステート(トップレベル、Animator.StringToHash("Roar")のハッシュと一致する名前)のみを持つ
    // AnimatorControllerをインメモリ生成する。アセットファイルとして保存しないため、
    // ScriptableObject.CreateInstanceではなくnew AnimatorController()で生成する
    // (AnimatorControllerはMotion/Objectを継承するUnityEngine.Objectであり、Textureなどと同様にnewで生成できる)。
    static AnimatorController CreateAnimatorControllerWithRoarState()
    {
        var controller = new AnimatorController();
        controller.AddLayer("Base Layer");
        controller.layers[0].stateMachine.AddState("Roar");
        return controller;
    }
}
