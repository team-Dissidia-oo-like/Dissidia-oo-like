using UnityEngine;

// ターゲットカーソル。TargetIcon_1/2の回転カーソル(RotatingIconをアタッチした子オブジェクト)を持つ。
// MoveToでフィールド上の敵オブジェクトの位置へその場で1回だけ位置合わせする(継続追従はしない)。
public class Target_ChildView : MonoBehaviour
{
    RectTransform _rectTransform;

    void Awake()
    {
        _rectTransform = (RectTransform)transform;
    }

    // worldPositionをcanvasRectTransform基準のローカル座標に変換し、その場で1回だけ位置を合わせる(継続追従はしない)
    public void MoveTo(Vector3 worldPosition, Camera worldCamera, RectTransform canvasRectTransform)
    {
        _rectTransform.anchoredPosition = WorldToCanvasUtility.Convert(worldPosition, worldCamera, canvasRectTransform);
    }
}
