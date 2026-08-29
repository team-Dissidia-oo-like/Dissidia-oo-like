using System.Collections.Generic;
using R3;
using UnityEngine;
using VContainer;

// EnemyStatus_ViewModel.Enemiesを元に、敵情報パネル(名前+ID+HPバー)を初期化時に1回だけ生成する。
// パーティ構成はバトル中に変化しないため、Turn_ParentViewのような動的な差し替え・アニメーションは不要。
public class EnemyStatus_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素の親
    [SerializeField] GameObject _nodePrefab; // 1要素分(名前+ID+HPバー)のプレハブ
    [SerializeField] List<Vector2> _slotPositions; // index 0 = Enemies先頭(PartyIndex最小)の配置座標 … 以降順に対応
    [SerializeField] CanvasGroup _canvasGroup; // 戦闘開始演出が完了するまで非表示にしておくためのCanvasGroup(初期値はalpha:0)

    [Inject]
    public void Construct(EnemyStatus_ViewModel viewModel, BattleIntro_ViewModel battleIntroViewModel)
    {
        var enemies = viewModel.Enemies;
        if (_slotPositions.Count < enemies.Count)
        {
            Debug.LogError($"{nameof(EnemyStatus_ParentView)}: _slotPositionsが{_slotPositions.Count}件しか設定されていません({enemies.Count}件必要です)。Inspectorで設定してください。");
            return;
        }

        for (int i = 0; i < enemies.Count; i++)
        {
            CreateNode(enemies[i], _slotPositions[i]);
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

    void CreateNode(CharacterStatus enemy, Vector2 position)
    {
        var instance = Instantiate(_nodePrefab, _nodeRoot);

        var rectTransform = instance.GetComponent<RectTransform>();
        if (rectTransform == null) Debug.LogError($"{_nodePrefab.name} にRectTransformがアタッチされていません");
        else rectTransform.anchoredPosition = position;

        var childView = instance.GetComponent<EnemyStatus_ChildView>();
        if (childView == null) Debug.LogError($"{_nodePrefab.name} にEnemyStatus_ChildViewがアタッチされていません");
        else childView.Setup(enemy);
    }
}
