using System.Collections.Generic;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

// BattleResult_ViewModel.Resultを購読し、勝敗確定時に画面暗転オーバーレイ+専用の結果パネルを表示するMonoBehaviour。
// BattlePause_ParentViewと同様のCanvasGroup+DOTweenパターンを使う。
// 勝利/敗北で色・フェードインの質感(Ease・所要時間)を変え、かつ勝利時のみ他の戦闘UI(ターンアイコン・
// HPアイコン等)を非表示にすることで演出に差を付ける(バウンドするスケール演出は安っぽく見えるためやめ、
// フェードインのみにした。2026-09-08検証でのレビュー指摘)。
// 登場アニメーションの再生完了はBattleResult_ViewModel経由でBattleResultStateへ通知し、
// 演出再生中にBattleResultManagerが決定入力を処理してしまわないようにする。
public class BattleResult_ParentView : MonoBehaviour
{
    [SerializeField] CanvasGroup _canvasGroup; // 勝敗確定まで非表示にしておくための全体CanvasGroup(初期値はalpha:0)

    [SerializeField] CanvasGroup _dimOverlay; // 画面暗転オーバーレイ(初期値alpha:0、_canvasGroupの子)
    [SerializeField] float _dimAlpha = 0.7f; // 暗転時のオーバーレイのalpha
    [SerializeField] float _dimFadeDuration = 0.3f; // 暗転フェードの再生時間(秒)

    [SerializeField] CanvasGroup _resultPanelCanvasGroup; // WIN/LOSEを表示する専用パネルのCanvasGroup(フェードインに使う。初期値alpha:0)
    [SerializeField] TMP_Text _resultText; // "WIN"/"LOSE"を表示するテキスト

    [SerializeField] Color _victoryColor = Color.yellow; // 勝利時のテキスト色
    [SerializeField] Color _defeatColor = Color.gray; // 敗北時のテキスト色

    [SerializeField] float _victoryFadeDuration = 0.5f; // 勝利時、パネルがフェードインする再生時間(秒)
    [SerializeField] Ease _victoryEase = Ease.OutSine; // 勝利時のフェードインのEase

    [SerializeField] float _defeatFadeDuration = 0.8f; // 敗北時、パネルがフェードインする再生時間(秒)
    [SerializeField] Ease _defeatEase = Ease.InSine; // 敗北時のフェードインのEase(勝利より緩やかな演出にする)

    [SerializeField] List<GameObject> _hideOnVictoryObjects; // 勝利時のみ非表示にする他の戦闘UI(ターンアイコン・HPアイコン等)

    BattleResult_ViewModel _viewModel;

    [Inject]
    public void Construct(BattleResult_ViewModel viewModel)
    {
        _viewModel = viewModel;
        _viewModel.Result.Subscribe(OnResultChanged).AddTo(this);
    }

    void OnResultChanged(BattleResult? result)
    {
        if (result is null) return;

        var isVictory = result == BattleResult.PlayerVictory;
        _resultText.text = isVictory ? "WIN" : "LOSE";
        _resultText.color = isVictory ? _victoryColor : _defeatColor;

        _canvasGroup.alpha = 1f;
        _canvasGroup.interactable = true;
        _canvasGroup.blocksRaycasts = true;

        _dimOverlay.DOFade(_dimAlpha, _dimFadeDuration);

        if (isVictory)
        {
            foreach (var hideOnVictoryObject in _hideOnVictoryObjects) hideOnVictoryObject.SetActive(false);
        }

        var fadeDuration = isVictory ? _victoryFadeDuration : _defeatFadeDuration;
        var ease = isVictory ? _victoryEase : _defeatEase;

        _resultPanelCanvasGroup.alpha = 0f;
        _resultPanelCanvasGroup.DOFade(1f, fadeDuration)
            .SetEase(ease)
            .OnComplete(() => _viewModel.NotifyPresentationComplete());
    }
}
