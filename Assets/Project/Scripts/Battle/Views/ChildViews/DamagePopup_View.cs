using DG.Tweening;
using TMPro;
using UnityEngine;

// ダメージ数値ポップアップ1件分の表示。DOJumpで跳ねる演出を再生した後、一定時間で自壊する。
// 全体攻撃時は複数体が同時に生成されうるため、AbilityNameObject_Viewと違い重複破棄の管理はせず自己完結で動く。
public class DamagePopup_View : MonoBehaviour
{
    [SerializeField] TMP_Text _damageText; // ダメージ数値を表示するテキスト(文字色は赤固定でInspectorに設定する)
    [SerializeField] float _displaySeconds = 1.2f; // 表示し続ける秒数(経過後に自壊)
    [SerializeField] float _jumpPower = 30f; // DOJumpで跳ねる高さ
    [SerializeField] float _jumpDuration = 0.3f; // DOJumpの再生時間(秒)

    public void Setup(int damage, bool playJumpAnimation = true)
    {
        _damageText.text = damage.ToString();

        if (playJumpAnimation)
        {
            var rectTransform = (RectTransform)transform;
            rectTransform.DOJumpAnchorPos(rectTransform.anchoredPosition, _jumpPower, 1, _jumpDuration)
                .SetLink(gameObject); // _displaySecondsが_jumpDurationより短く設定された場合でも、自壊時にTweenを確実に止める
        }

        Destroy(gameObject, _displaySeconds);
    }
}
