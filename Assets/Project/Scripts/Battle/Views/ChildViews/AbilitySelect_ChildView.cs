using DG.Tweening;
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

    // 表示演出の開始前に、アルファ値を即座に設定する(フェードインの初期状態づくり用)
    public void SetAlpha(float alpha)
    {
        var color = _frameImage.color;
        color.a = alpha;
        _frameImage.color = color;
    }

    // 表示/非表示演出用のフェード。TMP_Text向けのDOTween拡張は未導入のため、フレーム画像のみをsequenceに合流させる
    public void JoinFade(Sequence sequence, float targetAlpha, float duration)
    {
        sequence.Join(_frameImage.DOFade(targetAlpha, duration));
    }
}
