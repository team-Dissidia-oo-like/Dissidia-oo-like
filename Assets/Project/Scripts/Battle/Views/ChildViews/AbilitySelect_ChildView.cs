using UnityEngine;
using UnityEngine.UI;
using TMPro;

// アビリティ選択リストの1項目。選択中/非選択で背景フレーム(ability_on_icon/ability_off_icon)を切り替える。
// 使えないアビリティ(IsUsable=false)は枠と名前と残り回数を_unusableColorで乗算してグレーにする(D-146)。
// 内容が変化しているアビリティを裏返した後の変化用パネル(AbilitySelectEnhancedObject)も、このクラスで変化後の表示名を出す。
public class AbilitySelect_ChildView : MonoBehaviour
{
    [SerializeField] Image _frameImage;
    [SerializeField] Sprite _onImage;
    [SerializeField] Sprite _offImage;
    [SerializeField] TMP_Text _nameText;
    [SerializeField] TMP_Text _usesText; // 残り使用回数を「残り/最大」(例: 3/6)で出すテキスト。無制限のアビリティでは隠す
    [SerializeField] Color _unusableColor = new(0.5f, 0.5f, 0.5f, 1f); // 使えないアビリティの枠・名前に乗算する色(グレーアウト用)

    public RectTransform RectTransform => (RectTransform)transform;

    // 非表示演出で「選択されたアビリティ」を特定するために公開する
    public AbilityDataAsset Ability { get; private set; }

    // 変化後の表示名(EnhancedName)で表示しているか。裏返した後の変化用パネルならtrue
    public bool IsShowingEnhancedName { get; private set; }

    // 詳細説明の吹き出しに出すアビリティ。裏返した後はすり替わり先(例: 憑依斬(濡鳥))、それ以外はAbility
    public AbilityDataAsset DetailAbility { get; private set; }

    Color _frameDefaultColor;
    Color _nameDefaultColor;
    Color _usesDefaultColor;

    void Awake()
    {
        // プレハブに設定された元の色を覚えておき、使える/使えないで乗算の元に使う
        _frameDefaultColor = _frameImage.color;
        _nameDefaultColor = _nameText.color;
        _usesDefaultColor = _usesText.color;
    }

    // showEnhancedNameがtrueなら、アビリティ名の代わりに変化後の表示名を出す(裏返した後の変化用パネル向け)
    public void Setup(AbilitySelectElement element, bool showEnhancedName = false)
    {
        Ability = element.Ability;
        IsShowingEnhancedName = showEnhancedName;
        DetailAbility = showEnhancedName ? element.ResolvedAbility : element.Ability;
        _nameText.text = showEnhancedName ? element.EnhancedName : element.Ability.Name;

        var tint = element.IsUsable ? Color.white : _unusableColor;
        _frameImage.color = _frameDefaultColor * tint;
        _nameText.color = _nameDefaultColor * tint;

        // 回数に限りのあるアビリティだけ「残り/最大」を出す。使い切って0/3になってもグレーで出し続ける
        _usesText.gameObject.SetActive(element.RemainingUses.HasValue);
        _usesText.text = element.RemainingUses.HasValue ? $"{element.RemainingUses.Value}/{element.MaxUses}" : "";
        _usesText.color = _usesDefaultColor * tint;
    }

    public void SetSelected(bool isSelected)
    {
        _frameImage.sprite = isSelected ? _onImage : _offImage;
    }
}
