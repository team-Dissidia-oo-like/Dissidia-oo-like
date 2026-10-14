using UnityEngine;
using UnityEngine.UI;
using TMPro;

// アビリティ選択リストの1項目。選択中/非選択で背景フレーム(ability_on_icon/ability_off_icon)を切り替える。
// 使えないアビリティ(IsUsable=false)は枠と名前を_unusableColorで乗算してグレーにする(D-146)。
public class AbilitySelect_ChildView : MonoBehaviour
{
    [SerializeField] Image _frameImage;
    [SerializeField] Sprite _onImage;
    [SerializeField] Sprite _offImage;
    [SerializeField] TMP_Text _nameText;
    [SerializeField] Color _unusableColor = new(0.5f, 0.5f, 0.5f, 1f); // 使えないアビリティの枠・名前に乗算する色(グレーアウト用)

    public RectTransform RectTransform => (RectTransform)transform;

    // 非表示演出で「選択されたアビリティ」を特定するために公開する
    public AbilityDataAsset Ability { get; private set; }

    Color _frameDefaultColor;
    Color _nameDefaultColor;

    void Awake()
    {
        // プレハブに設定された元の色を覚えておき、使える/使えないで乗算の元に使う
        _frameDefaultColor = _frameImage.color;
        _nameDefaultColor = _nameText.color;
    }

    public void Setup(AbilitySelectElement element)
    {
        Ability = element.Ability;
        _nameText.text = element.Ability.Name;

        var tint = element.IsUsable ? Color.white : _unusableColor;
        _frameImage.color = _frameDefaultColor * tint;
        _nameText.color = _nameDefaultColor * tint;
    }

    public void SetSelected(bool isSelected)
    {
        _frameImage.sprite = isSelected ? _onImage : _offImage;
    }
}
