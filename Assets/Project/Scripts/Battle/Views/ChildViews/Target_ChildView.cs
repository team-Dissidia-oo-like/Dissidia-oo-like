using UnityEngine;

// ターゲットカーソル。選択中のみTargetIcon_1/2の回転カーソル(_cursorRoot)を表示する。
// MoveToでフィールド上の敵オブジェクトの位置へその場で1回だけ位置合わせする(継続追従はしない)。
public class Target_ChildView : MonoBehaviour
{
    [SerializeField] GameObject _cursorRoot;

    public void SetSelected(bool isSelected)
    {
        _cursorRoot.SetActive(isSelected);
    }

    // worldPositionをcanvasRectTransform基準のローカル座標に変換し、その場で1回だけ位置を合わせる(継続追従はしない)
    public void MoveTo(Vector3 worldPosition, Camera worldCamera, RectTransform canvasRectTransform)
    {
        ((RectTransform)transform).anchoredPosition = WorldToCanvasUtility.Convert(worldPosition, worldCamera, canvasRectTransform);
    }
}
