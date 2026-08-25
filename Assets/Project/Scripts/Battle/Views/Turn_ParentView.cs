using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using R3;
using VContainer;

// ターン順ストリップを、Turn_ViewModel.UpcomingTurnsに合わせて更新する。
// 初回は全スロットをスナップ配置するだけ、以降の更新は必ず「先頭が1件消化されて全体が1つ左へずれた」ことを意味するため、
// 差分比較はせず毎回シフトアニメーションとして扱う(TurnManagerがAdvanceTurnのたびに1回だけ更新を発火する前提)。
public class Turn_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot;
    [SerializeField] GameObject _nodePrefab;
    [SerializeField] List<Vector2> _slotPositions; // index 0 = 直近の手番 … 末尾 = 一番先の予測
    [SerializeField] Vector2 _spawnPosition; // 新規ノードが末尾スロットへスライドインしてくる開始位置
    [SerializeField] float _shiftDuration;
    [SerializeField] Ease _shiftEase = Ease.OutQuad;
    [SerializeField] float _exitScale; // 消化ノードが拡大していく目標スケール
    [SerializeField] float _exitDuration;

    Turn_ViewModel _viewModel;
    bool _isInitialized;

    readonly List<TurnNode_ChildView> _instances = new();

    [Inject]
    public void Construct(Turn_ViewModel viewModel)
    {
        _viewModel = viewModel;

        _viewModel.UpcomingTurns.Subscribe(UpdateNodes).AddTo(this);
    }

    void UpdateNodes(IReadOnlyList<TurnNode> nodes)
    {
        if (!_isInitialized)
        {
            SpawnInitial(nodes);
            return;
        }

        ShiftNodes(nodes);
    }

    void SpawnInitial(IReadOnlyList<TurnNode> nodes)
    {
        if (_slotPositions.Count < nodes.Count)
        {
            Debug.LogError($"{nameof(Turn_ParentView)}: _slotPositionsが{_slotPositions.Count}件しか設定されていません({nodes.Count}件必要です)。Inspectorで設定してください。");
            return;
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            _instances.Add(CreateNode(nodes[i], _slotPositions[i]));
        }
        _isInitialized = true;
    }

    void ShiftNodes(IReadOnlyList<TurnNode> nodes)
    {
        // 先頭(消化されたターン)は拡大+フェードで退場させてから破棄する。
        // このアニメーションが完全に終わるまで、左シフト/新規ノードのスライドインは開始しない。
        var exiting = _instances[0];
        _instances.RemoveAt(0);

        var exitSequence = DOTween.Sequence()
            .Join(exiting.RectTransform.DOScale(_exitScale, _exitDuration));
        exiting.JoinFadeOut(exitSequence, _exitDuration);
        exitSequence.OnComplete(() =>
        {
            Destroy(exiting.gameObject);
            ShiftRemainingAndSpawnNewest(nodes);
        });
    }

    void ShiftRemainingAndSpawnNewest(IReadOnlyList<TurnNode> nodes)
    {
        // 残りは1つ左のスロットへスライドしつつ、内容も最新のTurnNodeで更新する
        for (int i = 0; i < _instances.Count; i++)
        {
            _instances[i].Setup(nodes[i]);
            _instances[i].RectTransform.DOAnchorPos(_slotPositions[i], _shiftDuration).SetEase(_shiftEase);
        }

        // 末尾に新しいノードを追加し、末尾スロットへスライドインさせる
        int lastIndex = nodes.Count - 1;
        var newest = CreateNode(nodes[lastIndex], _spawnPosition);
        newest.RectTransform.DOAnchorPos(_slotPositions[lastIndex], _shiftDuration).SetEase(_shiftEase);
        _instances.Add(newest);
    }

    TurnNode_ChildView CreateNode(TurnNode node, Vector2 position)
    {
        var instance = Instantiate(_nodePrefab, _nodeRoot);

        var rectTransform = instance.GetComponent<RectTransform>();
        if (rectTransform == null) Debug.LogError($"{_nodePrefab.name} にRectTransformがアタッチされていません");
        else rectTransform.anchoredPosition = position;

        var childView = instance.GetComponent<TurnNode_ChildView>();
        if (childView == null) Debug.LogError($"{_nodePrefab.name} にTurnNode_ChildViewがアタッチされていません");
        else childView.Setup(node);

        return childView;
    }
}
