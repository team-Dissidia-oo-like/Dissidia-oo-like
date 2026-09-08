using R3;
using TMPro;
using UnityEngine;
using VContainer;

// BattleResult_ViewModel.Resultを購読し、勝敗確定時にテキスト("WIN"/"LOSE")を表示するMonoBehaviour。
// AllyStatus_ParentViewと同様のCanvasGroup制御パターン(初期値alpha:0、確定時にalpha:1/interactable:true/
// blocksRaycasts:trueへ切り替え)を使う。
public class BattleResult_ParentView : MonoBehaviour
{
    [SerializeField] CanvasGroup _canvasGroup; // 勝敗確定まで非表示にしておくためのCanvasGroup(初期値はalpha:0)
    [SerializeField] TMP_Text _resultText; // "WIN"/"LOSE"を表示するテキスト

    [Inject]
    public void Construct(BattleResult_ViewModel viewModel)
    {
        viewModel.Result.Subscribe(OnResultChanged).AddTo(this);
    }

    void OnResultChanged(BattleResult? result)
    {
        if (result is null) return;

        _resultText.text = result == BattleResult.PlayerVictory ? "WIN" : "LOSE";
        _canvasGroup.alpha = 1f;
        _canvasGroup.interactable = true;
        _canvasGroup.blocksRaycasts = true;
    }
}
