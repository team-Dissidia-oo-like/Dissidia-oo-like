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
    [SerializeField] Vector3 _zoomOffset; // ズーム完了時のカメラ位置(FaceEnemyで向いた正面方向を基準にしたローカルオフセット。例: (0,0,-8)で敵の8手前に立ち止まる)
    [SerializeField] float _zoomDuration = 3f; // ズームインにかける秒数
    [SerializeField] float _shakeStrength = 0.3f; // ズーム中の揺れの強さ
    [SerializeField] Vector3 _pullBackOffset; // PullBackAsyncでズーム位置から引く量(同じくローカルオフセット)
    [SerializeField] float _pullBackDuration = 0.5f; // 引きにかける秒数
    [SerializeField] Vector3 _defaultPosition; // 演出終了後に戻るワールド座標(Inspectorで、Playを開始する前のこのGameObjectのPositionと同じ値を指定する)
    [SerializeField] Vector3 _defaultEulerAngles; // 演出終了後に戻るワールドEuler角(Inspectorで、Playを開始する前のこのGameObjectのRotationと同じ値を指定する)
    [SerializeField] float _returnDuration = 1f; // 既定位置への復帰にかける秒数

    // 敵0番目のワールド座標の方角を正面(forward)にする。ズーム開始前に即座に(アニメーションなしで)呼ぶ想定
    public void FaceEnemy(Vector3 enemyWorldPosition)
    {
        transform.LookAt(enemyWorldPosition);
    }

    // FaceEnemyで向いた正面方向を基準に、敵0番目のワールド座標へ揺れを伴いながらズームインする
    public UniTask ZoomToEnemyAsync(Vector3 enemyWorldPosition)
    {
        var tcs = new UniTaskCompletionSource();
        var targetPosition = enemyWorldPosition + transform.TransformDirection(_zoomOffset);

        DOTween.Sequence()
            .Join(transform.DOMove(targetPosition, _zoomDuration).SetEase(Ease.InOutSine))
            .Join(_shakeTarget.DOShakePosition(_zoomDuration, _shakeStrength))
            .OnComplete(() => tcs.TrySetResult());

        return tcs.Task;
    }

    // 現在の正面方向を基準に、現在位置から_pullBackOffset分引く
    public UniTask PullBackAsync()
    {
        var tcs = new UniTaskCompletionSource();
        var targetPosition = transform.position + transform.TransformDirection(_pullBackOffset);

        transform.DOMove(targetPosition, _pullBackDuration)
            .OnComplete(() => tcs.TrySetResult());

        return tcs.Task;
    }

    // Inspectorで指定された既定位置/角度へ戻る
    public UniTask ReturnToDefaultAsync()
    {
        var tcs = new UniTaskCompletionSource();

        DOTween.Sequence()
            .Join(transform.DOMove(_defaultPosition, _returnDuration))
            .Join(transform.DORotate(_defaultEulerAngles, _returnDuration))
            .OnComplete(() => tcs.TrySetResult());

        return tcs.Task;
    }
}
