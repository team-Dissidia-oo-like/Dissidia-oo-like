using Cysharp.Threading.Tasks;
using Unity.Cinemachine;
using UnityEngine;

// 戦闘開始演出のうち、敵出現に合わせたカメラワークをCinemachineで制御するView。
// 各フェーズに対応するCinemachineCameraは、あらかじめシーン上で敵0番目の座標(既知の固定スロット位置)を
// 向くように配置・調整しておく想定で、実行時のLookAt/Follow設定・座標計算は行わない。このクラスは
// Priorityの切り替えタイミングのみを制御し、実際の移動・ブレンド・揺れはCinemachine Brain/vcam側の設定に任せる。
public class BattleIntroCamera_View : MonoBehaviour
{
    [SerializeField] CinemachineBrain _brain; // Main Cameraにアタッチされている想定のCinemachine Brain
    [SerializeField] CinemachineCamera _defaultCamera; // 演出前後の既定カメラ
    [SerializeField] CinemachineCamera _zoomCamera; // 敵0番目へズームインした状態のカメラ(あらかじめ向きを調整しておく)
    [SerializeField] CinemachineCamera _pullBackCamera; // ズーム後に引いた状態のカメラ(あらかじめ向きを調整しておく)

    const int ActivePriority = 20;
    const int InactivePriority = 10;

    void Awake()
    {
        _defaultCamera.Priority = ActivePriority;
        _zoomCamera.Priority = InactivePriority;
        _pullBackCamera.Priority = InactivePriority;
    }

    // _zoomCameraへ切り替える(ブレンド完了まで待つ)
    public UniTask ZoomToEnemyAsync() => SwitchToAsync(_zoomCamera);

    // _pullBackCameraへ切り替える(ブレンド完了まで待つ)
    public UniTask PullBackAsync() => SwitchToAsync(_pullBackCamera);

    // _defaultCameraへ切り替える(ブレンド完了まで待つ)
    public UniTask ReturnToDefaultAsync() => SwitchToAsync(_defaultCamera);

    // targetのPriorityだけを上げ、他を下げてCinemachine Brainにブレンドさせる。ブレンド完了まで待つ
    async UniTask SwitchToAsync(CinemachineCamera target)
    {
        _defaultCamera.Priority = target == _defaultCamera ? ActivePriority : InactivePriority;
        _zoomCamera.Priority = target == _zoomCamera ? ActivePriority : InactivePriority;
        _pullBackCamera.Priority = target == _pullBackCamera ? ActivePriority : InactivePriority;

        await UniTask.Yield(); // Cinemachine Brainがブレンドを開始するのを1フレーム待つ
        await UniTask.WaitUntil(() => !_brain.IsBlending);
    }
}
