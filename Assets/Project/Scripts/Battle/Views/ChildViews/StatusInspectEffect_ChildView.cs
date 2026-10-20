using TMPro;
using UnityEngine;
using UnityEngine.UI;

// バフ・デバフ確認画面の効果の行。頭上と同じアイコン・効果名・開閉の印と、開いているときだけ出す説明文を持つ。
// 説明文は行の中に開くので、開閉すると行の高さが変わる(親のVerticalLayoutGroupが詰め直す)。
public class StatusInspectEffect_ChildView : MonoBehaviour
{
    [SerializeField] Image _frameImage; // 行の背景。選択中/非選択でスプライトを切り替える
    [SerializeField] Sprite _onImage; // 選択中の背景
    [SerializeField] Sprite _offImage; // 非選択の背景
    [SerializeField] StatusEffectIcon_ChildView _icon; // 効果のアイコン(頭上の列と同じ見た目)
    [SerializeField] TMP_Text _nameText; // 効果名
    [SerializeField] TMP_Text _markText; // 開閉の印(閉じている: ▶ / 開いている: ▼)
    [SerializeField] GameObject _descriptionRoot; // 説明文の枠。開いているときだけ出す
    [SerializeField] TMP_Text _descriptionText; // 説明文。空なら「説明なし」
    [SerializeField] string _noDescriptionText = "説明なし"; // 説明文が空の効果を開いたときに出す文言

    public RectTransform RectTransform => (RectTransform)transform;

    public void Setup(StatusInspectRowData data)
    {
        _icon.Set(data.EffectIcon);
        _nameText.text = data.Name;
        _markText.text = data.IsExpanded ? "▼" : "▶";
        _descriptionRoot.SetActive(data.IsExpanded);
        _descriptionText.text = string.IsNullOrEmpty(data.Description) ? _noDescriptionText : data.Description;
    }

    public void SetSelected(bool isSelected)
    {
        _frameImage.sprite = isSelected ? _onImage : _offImage;
    }
}
