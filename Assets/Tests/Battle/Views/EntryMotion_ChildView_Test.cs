using System.Reflection;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;

// EntryMotion_ChildViewは「AnimatorのStateを名前で再生する口」だけを持つView。
// 再生対象のStateはAnimator.StringToHash("JumpIn")/("Roar")で解決され、
// Animatorにそのステートが存在しない場合(AnimationClip未作成・別レイヤーにしか無い等)は何もしない。
//
// AnimationClipそのものの再生結果(座標・尺)はPlayModeでないと検証できないため対象外とし、
// ここでは「どのStateへ遷移したか」をEditMode上でAnimator.Update(0f)による評価後の
// GetCurrentAnimatorStateInfo(0)で確認する。
// AnimatorControllerはアセットファイルを作らずnew AnimatorController()でインメモリ生成する
// (Tests.asmdefはincludePlatforms:EditorのためUnityEditor名前空間を参照できる)。
// なお、EditModeテストではAwakeが呼ばれないため、Awakeでキャッシュされる_animatorは
// CreateView内でリフレクションにより明示的に注入している(FieldCharacter_ParentView_Testと同じ方針)。
public class EntryMotion_ChildView_Test
{
    const string IdleStateName = "Idle"; // 既定ステート。JumpIn/Roarへ遷移していないことの確認に使う
    const string JumpInStateName = "JumpIn";
    const string RoarStateName = "Roar";

    GameObject _gameObject;
    Animator _animator;
    EntryMotion_ChildView _view;
    AnimatorController _controller;

    [TearDown]
    public void TearDown()
    {
        if (_gameObject != null)
        {
            Object.DestroyImmediate(_gameObject);
        }
        if (_controller != null)
        {
            Object.DestroyImmediate(_controller);
        }
        _gameObject = null;
        _animator = null;
        _view = null;
        _controller = null;
    }

    // AnimatorControllerが割り当てられていない(=どのステートも存在しない)場合、PlayJumpInは何もせず例外も投げない
    [Test]
    public void PlayJumpIn_AnimatorController未設定でも例外を投げない()
    {
        CreateView(stateNames: null);

        Assert.DoesNotThrow(() => _view.PlayJumpIn());
    }

    // AnimatorControllerが割り当てられていない場合、PlayRoarも何もせず例外を投げない
    [Test]
    public void PlayRoar_AnimatorController未設定でも例外を投げない()
    {
        CreateView(stateNames: null);

        Assert.DoesNotThrow(() => _view.PlayRoar());
    }

    // "JumpIn"ステートが存在する場合、PlayJumpInでそのステートへ遷移する(ステート名の綴りが実装と一致していることの検証も兼ねる)
    [Test]
    public void PlayJumpIn_JumpInステートが存在する場合はそのステートを再生する()
    {
        CreateView(JumpInStateName, RoarStateName);

        _view.PlayJumpIn();

        AssertCurrentState(JumpInStateName);
    }

    // "Roar"ステートが存在する場合、PlayRoarでそのステートへ遷移する
    [Test]
    public void PlayRoar_Roarステートが存在する場合はそのステートを再生する()
    {
        CreateView(JumpInStateName, RoarStateName);

        _view.PlayRoar();

        AssertCurrentState(RoarStateName);
    }

    // "JumpIn"が無く"Roar"だけが存在する場合、PlayJumpInは何も再生せず既定ステートのままになる(取り違えて別ステートを再生しない)
    [Test]
    public void PlayJumpIn_JumpInステートが存在しない場合は既定ステートのまま()
    {
        CreateView(RoarStateName);

        _view.PlayJumpIn();

        AssertCurrentState(IdleStateName);
    }

    // "Roar"が無く"JumpIn"だけが存在する場合、PlayRoarは何も再生せず既定ステートのままになる
    [Test]
    public void PlayRoar_Roarステートが存在しない場合は既定ステートのまま()
    {
        CreateView(JumpInStateName);

        _view.PlayRoar();

        AssertCurrentState(IdleStateName);
    }

    // Timelineのシグナル二重発火などでPlayJumpInが連続して呼ばれても例外を投げず、JumpInステートのままになる(べき等)
    [Test]
    public void PlayJumpIn_連続して呼んでも例外を投げずJumpInのまま()
    {
        CreateView(JumpInStateName, RoarStateName);

        _view.PlayJumpIn();
        Assert.DoesNotThrow(() => _view.PlayJumpIn());

        AssertCurrentState(JumpInStateName);
    }

    // 入場モーション再生中に咆哮モーションを要求した場合、後から呼んだ側のステートで上書きされる
    [Test]
    public void PlayRoar_PlayJumpInの直後に呼ぶとRoarで上書きされる()
    {
        CreateView(JumpInStateName, RoarStateName);

        _view.PlayJumpIn();
        _view.PlayRoar();

        AssertCurrentState(RoarStateName);
    }

    // Animator.Update(0f)で評価した後の現在ステートが、期待するステート名と一致することを確認する
    void AssertCurrentState(string expectedStateName)
    {
        _animator.Update(0f);

        Assert.AreEqual(Animator.StringToHash(expectedStateName), _animator.GetCurrentAnimatorStateInfo(0).shortNameHash,
            $"ステート'{expectedStateName}'が再生されているはず");
    }

    // stateNamesがnullの場合はAnimatorControllerを割り当てない(どのステートも存在しない状態)。
    // 指定した場合は既定ステート(Idle)に続けて各ステートを持つAnimatorControllerを割り当てる
    void CreateView(params string[] stateNames)
    {
        _gameObject = new GameObject(nameof(EntryMotion_ChildView));
        _animator = _gameObject.AddComponent<Animator>();

        if (stateNames != null)
        {
            _controller = CreateController(stateNames);
            _animator.runtimeAnimatorController = _controller;
        }

        _view = _gameObject.AddComponent<EntryMotion_ChildView>();

        // EditModeテストではAddComponentしてもAwakeが呼ばれず、EntryMotion_ChildViewがAwakeで
        // キャッシュするAnimator参照(_animator)がnullのままになる。
        // PlayJumpIn/PlayRoarの検証対象はキャッシュの取得方法ではなく再生するステートの選択のため、
        // Awakeと同じ結果(同一GameObjectのAnimator)をリフレクションで注入して前提を揃える
        SetPrivateField(_view, "_animator", _animator);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        field.SetValue(target, value);
    }

    // 指定したステートを持つAnimatorControllerをインメモリ生成する(アセットファイルとしては保存しない)。
    // 最初に追加したステートが既定ステートになるため、先頭にIdleを追加しておく
    static AnimatorController CreateController(params string[] stateNames)
    {
        var controller = new AnimatorController();
        controller.AddLayer("Base Layer");

        var stateMachine = controller.layers[0].stateMachine;
        stateMachine.AddState(IdleStateName);
        foreach (var stateName in stateNames)
        {
            stateMachine.AddState(stateName);
        }

        return controller;
    }
}
