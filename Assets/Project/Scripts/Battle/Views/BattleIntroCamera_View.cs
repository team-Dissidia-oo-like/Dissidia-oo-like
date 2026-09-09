using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

// 戦闘開始演出のうち、敵出現に合わせたカメラワーク(揺れを伴うズームイン・ズーム後の引き・既定位置への復帰)を
// 担当するView。Battleシーンの、Main Cameraを子に持つRig用GameObjectにアタッチする想定
// (このGameObject自身のTransformをズーム移動の対象とし、実際の揺れは子であるMain Camera側の
// ローカル位置(_shakeTarget)に適用することで、移動と揺れが同一Transformの位置プロパティを
// 同時に奪い合わないようにしている)。
public class BattleIntroCamera_View : MonoBehaviour
{
    [SerializeField] Transform _shakeTarget; // 揺れを与える対象(Main Camera本体。このGameObjectの子)
    [SerializeField] Vector3 _zoomOffset; // ズーム完了時のカメラ位置(敵0番目のワールド座標からのオフセット)
    [SerializeField] float _zoomDuration = 3f; // ズームインにかける秒数
    [SerializeField] float _shakeStrength = 0.3f; // ズーム中の揺れの強さ
    [SerializeField] Vector3 _pullBackOffset; // PullBackAsyncでズーム位置から引く量
    [SerializeField] float _pullBackDuration = 0.5f; // 引きにかける秒数
    [SerializeField] float _returnDuration = 1f; // 既定位置への復帰にかける秒数

    Vector3 _defaultPosition;
    Quaternion _defaultRotation;

    void Awake()
    {
        _defaultPosition = transform.position;
        _defaultRotation = transform.rotation;
    }

    // 敵0番目のワールド座標へ、揺れを伴いながらズームインする
    public UniTask ZoomToEnemyAsync(Vector3 enemyWorldPosition)
    {
        var tcs = new UniTaskCompletionSource();
        var targetPosition = enemyWorldPosition + _zoomOffset;

        DOTween.Sequence()
            .Join(transform.DOMove(targetPosition, _zoomDuration).SetEase(Ease.InOutSine))
            .Join(_shakeTarget.DOShakePosition(_zoomDuration, _shakeStrength))
            .OnComplete(() => tcs.TrySetResult());

        return tcs.Task;
    }

    // 現在位置から_pullBackOffset分引く
    public UniTask PullBackAsync()
    {
        var tcs = new UniTaskCompletionSource();
        var targetPosition = transform.position + _pullBackOffset;

        transform.DOMove(targetPosition, _pullBackDuration)
            .OnComplete(() => tcs.TrySetResult());

        return tcs.Task;
    }

    // Awakeで保持した既定位置/回転へ戻る
    public UniTask ReturnToDefaultAsync()
    {
        var tcs = new UniTaskCompletionSource();

        DOTween.Sequence()
            .Join(transform.DOMove(_defaultPosition, _returnDuration))
            .Join(transform.DORotateQuaternion(_defaultRotation, _returnDuration))
            .OnComplete(() => tcs.TrySetResult());

        return tcs.Task;
    }
}
