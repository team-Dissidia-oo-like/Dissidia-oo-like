using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Utils;

// BattleIntroCamera_ViewはDOTweenのOnComplete経由でUniTaskを完了させるが、
// このプロジェクトのEditModeテストはUnityのUpdateループを進行させる仕組み(PlayModeテスト)を持たないため、
// ズーム/引き/復帰そのものの完了(Tweenの進行結果)は検証できない(DamagePopup_View_Test等と同じ理由)。
// ここでは、FaceEnemyの同期的な向き変更と、各Async系メソッドが呼び出し直後に
// 例外を投げず・同期的には完了しない(Pending)Taskを返すという契約のみを検証する。
public class BattleIntroCamera_View_Test
{
    GameObject _rigObject;
    Transform _shakeTarget;
    BattleIntroCamera_View _view;

    static readonly Vector3 InitialPosition = new Vector3(1f, 2f, 3f);
    static readonly Quaternion InitialRotation = Quaternion.Euler(0f, 45f, 0f);

    [SetUp]
    public void SetUp()
    {
        _rigObject = new GameObject("BattleIntroCamera_View");
        _rigObject.transform.position = InitialPosition;
        _rigObject.transform.rotation = InitialRotation;

        var shakeTargetObject = new GameObject("Main Camera");
        shakeTargetObject.transform.SetParent(_rigObject.transform);
        _shakeTarget = shakeTargetObject.transform;

        _view = _rigObject.AddComponent<BattleIntroCamera_View>();
        SetPrivateField(_view, "_shakeTarget", _shakeTarget);
    }

    [TearDown]
    public void TearDown()
    {
        if (_rigObject != null)
        {
            Object.DestroyImmediate(_rigObject);
        }
    }

    // 敵のワールド座標の方向を正面(forward)にする
    [Test]
    public void FaceEnemy_敵座標の方向を正面にする()
    {
        var enemyWorldPosition = InitialPosition + new Vector3(4f, 1f, 6f);
        var expectedForward = (enemyWorldPosition - InitialPosition).normalized;

        _view.FaceEnemy(enemyWorldPosition);

        Assert.That(_rigObject.transform.forward, Is.EqualTo(expectedForward).Using(Vector3EqualityComparer.Instance));
    }

    // FaceEnemyは回転のみを変更し、position自体は変化させない
    [Test]
    public void FaceEnemy_position自体は変化しない()
    {
        var enemyWorldPosition = InitialPosition + new Vector3(4f, 1f, 6f);

        _view.FaceEnemy(enemyWorldPosition);

        Assert.That(_rigObject.transform.position, Is.EqualTo(InitialPosition).Using(Vector3EqualityComparer.Instance));
    }

    // 呼び出し前の回転がどのような向きであっても、FaceEnemy後は敵座標の方向を正面にする(前の回転を上書きする)
    [Test]
    public void FaceEnemy_呼び出し前の回転に関わらず敵座標の方向を正面にする()
    {
        var enemyWorldPosition = InitialPosition + new Vector3(4f, 1f, 6f);
        var expectedForward = (enemyWorldPosition - InitialPosition).normalized;
        _rigObject.transform.rotation = Quaternion.Euler(0f, 180f, 90f);

        _view.FaceEnemy(enemyWorldPosition);

        Assert.That(_rigObject.transform.forward, Is.EqualTo(expectedForward).Using(Vector3EqualityComparer.Instance));
    }

    // 敵座標が現在位置と同一(方向ベクトルがゼロ)でも例外を投げない
    [Test]
    public void FaceEnemy_敵座標が現在位置と同一でも例外を投げない()
    {
        Assert.DoesNotThrow(() => _view.FaceEnemy(InitialPosition));
    }

    // 連続で呼び出した場合、最後に指定した敵座標の方向を正面にする
    [Test]
    public void FaceEnemy_連続で呼び出すと最後の座標の方向を正面にする()
    {
        var firstEnemyPosition = InitialPosition + new Vector3(4f, 1f, 6f);
        var secondEnemyPosition = InitialPosition + new Vector3(-3f, 2f, 5f);
        var expectedForward = (secondEnemyPosition - InitialPosition).normalized;

        _view.FaceEnemy(firstEnemyPosition);
        _view.FaceEnemy(secondEnemyPosition);

        Assert.That(_rigObject.transform.forward, Is.EqualTo(expectedForward).Using(Vector3EqualityComparer.Instance));
    }

    // ZoomToEnemyAsyncは呼び出し直後、例外を投げずPending状態のTaskを返す(DOTweenのOnCompleteはフレーム経過後にしか呼ばれない)
    [Test]
    public void ZoomToEnemyAsync_呼び出し直後はPending状態のTaskを返す()
    {
        UniTask task = default;

        Assert.DoesNotThrow(() => task = _view.ZoomToEnemyAsync(Vector3.zero));
        Assert.AreEqual(UniTaskStatus.Pending, task.Status);
    }

    // PullBackAsyncは、ZoomToEnemyAsyncを経ていない状態で単体で呼んでも例外を投げずPending状態のTaskを返す
    [Test]
    public void PullBackAsync_単体で呼び出しても例外を投げずPending状態のTaskを返す()
    {
        UniTask task = default;

        Assert.DoesNotThrow(() => task = _view.PullBackAsync());
        Assert.AreEqual(UniTaskStatus.Pending, task.Status);
    }

    // ReturnToDefaultAsyncも同様に、他のメソッドを経ていない状態で単体で呼んでも例外を投げずPending状態のTaskを返す
    [Test]
    public void ReturnToDefaultAsync_単体で呼び出しても例外を投げずPending状態のTaskを返す()
    {
        UniTask task = default;

        Assert.DoesNotThrow(() => task = _view.ReturnToDefaultAsync());
        Assert.AreEqual(UniTaskStatus.Pending, task.Status);
    }

    // _defaultPositionに設定した値が、そのままフィールドから読み取れる(Inspectorでの指定を模したSerializeFieldへの代入)
    [Test]
    public void _defaultPosition_設定した値が読み取れる()
    {
        var expected = new Vector3(10f, 20f, 30f);

        SetPrivateField(_view, "_defaultPosition", expected);

        Assert.AreEqual(expected, GetPrivateField(_view, "_defaultPosition"));
    }

    // _defaultEulerAnglesに設定した値が、そのままフィールドから読み取れる(Inspectorでの指定を模したSerializeFieldへの代入)
    [Test]
    public void _defaultEulerAngles_設定した値が読み取れる()
    {
        var expected = new Vector3(15f, 90f, -45f);

        SetPrivateField(_view, "_defaultEulerAngles", expected);

        Assert.AreEqual(expected, GetPrivateField(_view, "_defaultEulerAngles"));
    }

    // _defaultPosition/_defaultEulerAnglesにInitialPosition/InitialRotationとは異なる値を明示的に設定した状態でも、
    // ReturnToDefaultAsyncは例外を投げずPending状態のTaskを返す(DOTweenのOnCompleteはフレーム経過後にしか呼ばれない)
    [Test]
    public void ReturnToDefaultAsync_defaultPositionとdefaultEulerAnglesを設定した状態でも例外を投げずPending状態のTaskを返す()
    {
        SetPrivateField(_view, "_defaultPosition", new Vector3(10f, 20f, 30f));
        SetPrivateField(_view, "_defaultEulerAngles", new Vector3(15f, 90f, -45f));
        UniTask task = default;

        Assert.DoesNotThrow(() => task = _view.ReturnToDefaultAsync());
        Assert.AreEqual(UniTaskStatus.Pending, task.Status);
    }

    // 前回のズーム演出が完了しないうちに次のズーム要求が来ても(多重要求)、例外を投げない
    [Test]
    public void ZoomToEnemyAsync_連続で呼んでも例外を投げない()
    {
        _view.ZoomToEnemyAsync(new Vector3(0f, 0f, 5f));

        Assert.DoesNotThrow(() => _view.ZoomToEnemyAsync(new Vector3(1f, 0f, 6f)));
    }

    static object GetPrivateField(object target, string fieldName)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        return field.GetValue(target);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        field.SetValue(target, value);
    }
}
