using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 対象選択リストの1項目。選択中のみTargetIcon_1/2の回転カーソル(_cursorRoot)を表示する。
public class Target_ChildView : MonoBehaviour
{
    [SerializeField] Image _iconImage;
    [SerializeField] TMP_Text _nameText;
    [SerializeField] GameObject _cursorRoot;

    public void Setup(TargetSelectElement element)
    {
        _iconImage.sprite = element.Target.Icon;
        _nameText.text = element.Target.Name;
    }

    public void SetSelected(bool isSelected)
    {
        _cursorRoot.SetActive(isSelected);
    }
}
