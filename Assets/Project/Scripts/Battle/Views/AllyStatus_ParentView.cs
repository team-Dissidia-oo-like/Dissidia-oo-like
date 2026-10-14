using System.Collections.Generic;
using R3;
using UnityEngine;
using VContainer;

// AllyStatus_ViewModel.Alliesを元に、味方情報パネル(アイコン+HPバー)を初期化時に1回だけ生成する。
// パーティ構成はバトル中に変化しないため、Turn_ParentViewのような動的な差し替え・アニメーションは不要。
public class AllyStatus_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素の親
    [SerializeField] GameObject _nodePrefab; // 1要素分(アイコン+HPバー)のプレハブ
    [SerializeField] List<Vector2> _slotPositions; // index 0 = Allies先頭(PartyIndex最小)の配置座標 … 以降順に対応
    [SerializeField] CanvasGroup _canvasGroup; // 戦闘開始演出が完了するまで非表示にしておくためのCanvasGroup(初期値はalpha:0)

    [Inject]
    public void Construct(AllyStatus_ViewModel viewModel, BattleIntro_ViewModel battleIntroViewModel, StatusEffectDisplay_ViewModel statusEffectDisplayViewModel)
    {
        var allies = viewModel.Allies;
        if (_slotPositions.Count < allies.Count)
        {
            Debug.LogError($"{nameof(AllyStatus_ParentView)}: _slotPositionsが{_slotPositions.Count}件しか設定されていません({allies.Count}件必要です)。Inspectorで設定してください。");
            return;
        }

        for (int i = 0; i < allies.Count; i++)
        {
            CreateNode(allies[i], _slotPositions[i], statusEffectDisplayViewModel);
        }

        battleIntroViewModel.IsIntroFinished.Subscribe(ShowIfIntroFinished).AddTo(this);
    }

    // 戦闘開始演出(FieldCharacter_ParentView)の完了通知を受けて表示する
    void ShowIfIntroFinished(bool isFinished)
    {
        if (!isFinished) return;
        _canvasGroup.alpha = 1f;
        _canvasGroup.interactable = true;
        _canvasGroup.blocksRaycasts = true;
    }

    void CreateNode(CharacterStatus ally, Vector2 position, StatusEffectDisplay_ViewModel statusEffectDisplayViewModel)
    {
        var instance = Instantiate(_nodePrefab, _nodeRoot);

        var rectTransform = instance.GetComponent<RectTransform>();
        if (rectTransform == null) Debug.LogError($"{_nodePrefab.name} にRectTransformがアタッチされていません");
        else rectTransform.anchoredPosition = position;

        var childView = instance.GetComponent<AllyStatus_ChildView>();
        if (childView == null) Debug.LogError($"{_nodePrefab.name} にAllyStatus_ChildViewがアタッチされていません");
        else
        {
            childView.Setup(ally);
            childView.BindStatusEffects(statusEffectDisplayViewModel.ObserveEffects(ally.Id));
        }
    }
}
