using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

// BattlePause_ViewModel.IsPaused/State/CursorIndexの変化に応じて、画面暗転オーバーレイ・
// ポーズメニュー(Main: リタイア/戻る、RetireConfirm: リタイアの最終確認)・クエスト情報オブジェクトの
// 表示/非表示を切り替える。Target_ChildViewと同様、シーンにあらかじめ配置した固定インスタンスを
// SetActiveで出し入れする方式を取り、動的なInstantiate/Destroyはしない。
// 一時停止中はTime.timeScale = 0になるため、このView自身のフェードだけはSetUpdate(true)で
// タイムスケールの影響を受けないようにする。
public class BattlePause_ParentView : MonoBehaviour
{
    // PauseMenuCanvas全体を非表示・非インタラクティブにしておくための全体CanvasGroup(初期値alpha:0)。
    // BattleResult_ParentView._canvasGroupと同じ役割・パターン(ticket-171)。
    [SerializeField] CanvasGroup _canvasGroup;

    [SerializeField] CanvasGroup _dimOverlay;
    [SerializeField] float _dimAlpha;
    [SerializeField] float _fadeDuration;

    [SerializeField] GameObject _menuRoot; // Main: 「リタイア」「戻る」
    [SerializeField] List<TMP_Text> _menuItemTexts; // index0=リタイア/index1=戻る

    [SerializeField] GameObject _retireConfirmRoot; // RetireConfirm: 「リタイアする」「戻る」
    [SerializeField] List<TMP_Text> _retireConfirmItemTexts; // index0=リタイアする/index1=戻る

    [SerializeField] List<GameObject> _questInfoObjects; // クエスト情報表示オブジェクト(座標はシーン上で指定済み)

    [SerializeField] Color _highlightColor = Color.yellow; // 選択中の項目の文字色

    BattlePause_ViewModel _viewModel;

    // 非選択時に戻す元の文字色(Inspectorで設定された色をキャッシュしておく)
    List<Color> _menuItemNormalColors;
    List<Color> _retireConfirmItemNormalColors;

    [Inject]
    public void Construct(BattlePause_ViewModel viewModel)
    {
        _viewModel = viewModel;

        _menuItemNormalColors = _menuItemTexts.Select(t => t.color).ToList();
        _retireConfirmItemNormalColors = _retireConfirmItemTexts.Select(t => t.color).ToList();

        _viewModel.IsPaused.Subscribe(OnPauseChanged).AddTo(this);
        _viewModel.State.Subscribe(UpdateMenuVisibility).AddTo(this);
        _viewModel.CursorIndex.Subscribe(UpdateCursorHighlight).AddTo(this);
    }

    void OnPauseChanged(bool isPaused)
    {
        if (isPaused)
        {
            _canvasGroup.alpha = 1f;
            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;

            // UpdateMenuVisibility側のガード(IsPaused.CurrentValue参照)がBattlePauseMenuManager経由の
            // State変化(ForceNotify)に対して古い値を見てしまう懸念(レビュー指摘)を避けるため、
            // ここではIsPaused自身のコールバック内(=falseでないと保証された状態)から直接呼び出す
            UpdateMenuVisibility(_viewModel.State.CurrentValue);
            foreach (var questInfoObject in _questInfoObjects) questInfoObject.SetActive(true);
            _dimOverlay.DOFade(_dimAlpha, _fadeDuration).SetUpdate(UpdateType.Normal, true);
        }
        else
        {
            // 戦闘に戻る際は、先にメニュー・クエスト情報を非表示にしてから背景のフェードアウトを始める(レビュー指摘)
            _menuRoot.SetActive(false);
            _retireConfirmRoot.SetActive(false);
            foreach (var questInfoObject in _questInfoObjects) questInfoObject.SetActive(false);
            _dimOverlay.DOFade(0f, _fadeDuration).SetUpdate(UpdateType.Normal, true);

            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
        }
    }

    void UpdateMenuVisibility(BattlePauseMenuState state)
    {
        if (!_viewModel.IsPaused.CurrentValue) return;

        _menuRoot.SetActive(state == BattlePauseMenuState.Main);
        _retireConfirmRoot.SetActive(state == BattlePauseMenuState.RetireConfirm);

        // 表示するメニューが切り替わった時点のカーソル位置でハイライトを必ず再適用する。
        // CursorIndexの値自体が変化していない遷移(例: RetireConfirmでカーソル1のまま「戻る」を確定しMainへ戻る)では
        // CursorIndexの購読側だけに任せると更新されないため、表示切替のたびに明示的に呼び直す
        UpdateCursorHighlight(_viewModel.CursorIndex.CurrentValue);
    }

    void UpdateCursorHighlight(int cursorIndex)
    {
        var isMain = _viewModel.State.CurrentValue == BattlePauseMenuState.Main;
        var texts = isMain ? _menuItemTexts : _retireConfirmItemTexts;
        var normalColors = isMain ? _menuItemNormalColors : _retireConfirmItemNormalColors;
        for (int i = 0; i < texts.Count; i++)
        {
            var isSelected = i == cursorIndex;
            texts[i].fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
            texts[i].color = isSelected ? _highlightColor : normalColors[i];
        }
    }
}
