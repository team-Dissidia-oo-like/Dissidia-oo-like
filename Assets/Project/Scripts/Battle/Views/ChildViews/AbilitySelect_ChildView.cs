using UnityEngine;
using UnityEngine.UI;
using TMPro;

// アビリティ選択リストの1項目。選択中/非選択で背景フレーム(ability_on_icon/ability_off_icon)を切り替える。
public class AbilitySelect_ChildView : MonoBehaviour
{
    [SerializeField] Image _frameImage;
    [SerializeField] Sprite _onImage;
    [SerializeField] Sprite _offImage;
    [SerializeField] TMP_Text _nameText;

    public RectTransform RectTransform => (RectTransform)transform;

    public void Setup(AbilitySelectElement element)
    {
        _nameText.text = element.Ability.Name;
    }

    public void SetSelected(bool isSelected)
    {
        _frameImage.sprite = isSelected ? _onImage : _offImage;
    }
}
