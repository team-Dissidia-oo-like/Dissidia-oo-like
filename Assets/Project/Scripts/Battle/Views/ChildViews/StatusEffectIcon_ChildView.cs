using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 状態効果アイコン1個。画像(未設定ならバフ/デバフの色の地+効果名の1文字目の仮表示)・格の縁取り・残りターン数を描く。
// StatusEffectList_Viewが10個生成して使い回すため、Setは前回の表示を必ず上書きする(残さない)。
public class StatusEffectIcon_ChildView : MonoBehaviour
{
    [SerializeField] Image _iconImage; // 効果アイコン画像。画像が無いときはspriteを外し、colorを仮表示の地の色にする
    [SerializeField] TMP_Text _placeholderText; // 仮表示の文字(効果名の1文字目)。画像があるとき・効果名が空のときは出さない
    [SerializeField] Image _frameImage; // 格の縁取り。無枠なら非表示
    [SerializeField] TMP_Text _remainingTurnsText; // 残りターン数(アイコン右下)
    [SerializeField] Color _buffColor = new(0.25f, 0.45f, 0.9f); // 仮表示の地の色(バフ、青系)
    [SerializeField] Color _debuffColor = new(0.85f, 0.25f, 0.25f); // 仮表示の地の色(デバフ、赤系)
    [SerializeField] Color _silverFrameColor = new(0.78f, 0.8f, 0.85f); // 銀枠の縁取りの色
    [SerializeField] Color _goldFrameColor = new(0.95f, 0.78f, 0.2f); // 金枠の縁取りの色

    public void Set(StatusEffectIconData data)
    {
        var hasIcon = data.Icon != null;
        _iconImage.sprite = data.Icon;
        _iconImage.color = hasIcon ? Color.white : (data.IsBuff ? _buffColor : _debuffColor);

        _placeholderText.text = hasIcon ? string.Empty : data.PlaceholderLetter;
        _placeholderText.enabled = !hasIcon && !string.IsNullOrEmpty(data.PlaceholderLetter);

        _frameImage.enabled = data.Frame != EffectFrame.None;
        _frameImage.color = data.Frame == EffectFrame.Gold ? _goldFrameColor : _silverFrameColor;

        _remainingTurnsText.text = data.RemainingTurns.ToString();
    }
}
