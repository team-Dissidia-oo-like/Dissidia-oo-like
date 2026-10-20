using TMPro;
using UnityEngine;
using UnityEngine.UI;

// バフ・デバフ確認画面のキャラの行。キャラのアイコン・名前・開閉の印と、開いていて効果が1つも無いときの「付与なし」を出す。
public class StatusInspectCharacter_ChildView : MonoBehaviour
{
    [SerializeField] Image _frameImage; // 行の背景。選択中/非選択でスプライトを切り替える
    [SerializeField] Sprite _onImage; // 選択中の背景
    [SerializeField] Sprite _offImage; // 非選択の背景
    [SerializeField] Image _iconImage; // キャラのアイコン(キャラアセットのIcon)
    [SerializeField] TMP_Text _nameText; // キャラ名(敵はA/B/C付き)
    [SerializeField] TMP_Text _markText; // 開閉の印(閉じている: ▶ / 開いている: ▼)
    [SerializeField] GameObject _emptyLabel; // 開いていて効果が1つも無いときだけ出す「付与なし」

    public RectTransform RectTransform => (RectTransform)transform;

    // hasNoEffects: 開いているのに効果の行が1つも無いときtrue(「付与なし」を出す)
    public void Setup(StatusInspectRowData data, bool hasNoEffects)
    {
        _iconImage.sprite = data.Icon;
        _iconImage.enabled = data.Icon != null;
        _nameText.text = data.Name;
        _markText.text = data.IsExpanded ? "▼" : "▶";
        _emptyLabel.SetActive(data.IsExpanded && hasNoEffects);
    }

    public void SetSelected(bool isSelected)
    {
        _frameImage.sprite = isSelected ? _onImage : _offImage;
    }
}
