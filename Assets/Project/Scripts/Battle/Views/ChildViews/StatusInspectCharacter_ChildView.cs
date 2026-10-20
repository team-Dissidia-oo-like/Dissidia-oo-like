using TMPro;
using UnityEngine;
using UnityEngine.UI;

// バフ・デバフ確認画面のキャラの行。キャラのアイコン・名前・開閉の印と、開いていて効果が1つも無いときの「付与なし」を出す。
public class StatusInspectCharacter_ChildView : MonoBehaviour
{
    [SerializeField] Image _frameImage; // 行の背景。選択中/非選択で色を切り替える
    [SerializeField] Color _selectedColor = new(0.95f, 0.75f, 0.25f, 0.9f); // 選択中の背景色
    [SerializeField] Color _normalColor = new(0.1f, 0.12f, 0.2f, 0.85f); // 非選択の背景色
    [SerializeField] Image _iconImage; // キャラのアイコン(キャラアセットのIcon)
    [SerializeField] TMP_Text _nameText; // キャラ名(敵はA/B/C付き)
    [SerializeField] TMP_Text _markText; // 開閉の印
    [SerializeField] string _collapsedMark = "＋"; // 閉じているときの印(フォントに無い文字を指定すると□になるので注意)
    [SerializeField] string _expandedMark = "－"; // 開いているときの印
    [SerializeField] GameObject _emptyLabel; // 開いていて効果が1つも無いときだけ出す「付与なし」

    public RectTransform RectTransform => (RectTransform)transform;

    // hasNoEffects: 開いているのに効果の行が1つも無いときtrue(「付与なし」を出す)
    public void Setup(StatusInspectRowData data, bool hasNoEffects)
    {
        _iconImage.sprite = data.Icon;
        _iconImage.enabled = data.Icon != null;
        _nameText.text = data.Name;
        _markText.text = data.IsExpanded ? _expandedMark : _collapsedMark;
        _emptyLabel.SetActive(data.IsExpanded && hasNoEffects);
    }

    public void SetSelected(bool isSelected)
    {
        _frameImage.color = isSelected ? _selectedColor : _normalColor;
    }
}
