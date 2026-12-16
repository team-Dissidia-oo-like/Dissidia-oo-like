using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

// ダメージ数値ポップアップ1件分の表示。一定時間で自壊する。
// 全体攻撃時は複数体が同時に生成されうるため、AbilityNameObject_Viewと違い重複破棄の管理はせず自己完結で動く。
// ヒットごとのダメージ表示用と、終了時の合計ダメージ表示用でプレハブを分けて使う(_playJumpAnimationの値が異なる)。
public class DamagePopup_View : MonoBehaviour
{
    [SerializeField] TMP_Text _damageText; // ダメージ数値を表示するテキスト(文字色は赤固定でInspectorに設定する)
    [SerializeField] string _textFormat = "{0}"; // 表示文言のフォーマット({0}にダメージ数値が入る)。合計ダメージ用プレハブでは"Total Damage\n{0}"等に変更する
    [SerializeField] float _displaySeconds = 1.2f; // 表示し続ける秒数(経過後に自壊)
    [SerializeField] bool _playJumpAnimation = true; // DOJumpで跳ねる演出を再生するかどうか(合計ダメージ表示用プレハブではOFFにする)
    [SerializeField] float _jumpPower = 30f; // DOJumpで跳ねる高さ
    [SerializeField] float _jumpDuration = 0.3f; // DOJumpの再生時間(秒)

    // onDisappearedは自壊直前(表示終了の瞬間)に呼ばれる。合計ダメージ表示側で、他の演出(ターンアイコンの退場等)を
    // このポップアップが消えるまで待たせるために使う(#134)
    public void Setup(int damage, Action onDisappeared = null)
    {
        _damageText.text = string.Format(_textFormat, damage);

        if (_playJumpAnimation)
        {
            var rectTransform = (RectTransform)transform;
            rectTransform.DOJumpAnchorPos(rectTransform.anchoredPosition, _jumpPower, 1, _jumpDuration)
                .SetLink(gameObject); // _displaySecondsが_jumpDurationより短く設定された場合でも、自壊時にTweenを確実に止める
        }

        DOVirtual.DelayedCall(_displaySeconds, () =>
        {
            onDisappeared?.Invoke();
            Destroy(gameObject);
        }).SetLink(gameObject);
    }
}
