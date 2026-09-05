using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 対象選択リストの1項目。選択中のみTargetIcon_1/2の回転カーソル(_cursorRoot)を表示する。
// 敵ターゲットカーソル用途では、MoveToでフィールド上の敵オブジェクトの位置へその場で1回だけ位置合わせする(継続追従はしない)。
public class Target_ChildView : MonoBehaviour
{
    [SerializeField] Image _iconImage;
    [SerializeField] TMP_Text _nameText;
    [SerializeField] GameObject _cursorRoot;

    RectTransform _rectTransform;

    void Awake()
    {
        _rectTransform = (RectTransform)transform;
    }

    public void Setup(TargetSelectElement element)
    {
        _iconImage.sprite = element.Target.Icon;
        _nameText.text = element.Target.Name;
    }

    public void SetSelected(bool isSelected)
    {
        _cursorRoot.SetActive(isSelected);
    }

    // worldPositionをcanvasRectTransform基準のローカル座標に変換し、その場で1回だけ位置を合わせる(継続追従はしない)
    public void MoveTo(Vector3 worldPosition, Camera worldCamera, RectTransform canvasRectTransform)
    {
        _rectTransform.anchoredPosition = WorldToCanvasUtility.Convert(worldPosition, worldCamera, canvasRectTransform);
    }
}
