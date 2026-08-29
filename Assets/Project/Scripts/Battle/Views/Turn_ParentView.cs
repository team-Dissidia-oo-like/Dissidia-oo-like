using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using R3;
using VContainer;

// ターン順ストリップを、Turn_ViewModel.UpcomingTurnsに合わせて更新する。
// 初回は全スロットをスナップ配置するだけ、以降の更新は必ず「先頭が1件消化されて全体が1つ左へずれた」ことを意味するため、
// 差分比較はせず毎回シフトアニメーションとして扱う(TurnManagerがAdvanceTurnのたびに1回だけ更新を発火する前提)。
// 更新が短時間に連続で発火した場合(例: プレイヤーのEndTurn直後に敵のEndTurnが続く)でもシフト演出が重ならないよう、
// キューに積んで前の演出が完全に終わってから次を開始する。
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
    [SerializeField] CanvasGroup _canvasGroup; // 戦闘開始演出が完了するまで非表示にしておくためのCanvasGroup(初期値はalpha:0)

    Turn_ViewModel _viewModel;
    bool _isInitialized;
    bool _isAnimating;

    readonly List<TurnNode_ChildView> _instances = new();
    readonly Queue<IReadOnlyList<TurnNode>> _pendingShifts = new();

    [Inject]
    public void Construct(Turn_ViewModel viewModel, BattleIntro_ViewModel battleIntroViewModel)
    {
        _viewModel = viewModel;

        _viewModel.UpcomingTurns.Subscribe(UpdateNodes).AddTo(this);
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

    void UpdateNodes(IReadOnlyList<TurnNode> nodes)
    {
        if (!_isInitialized)
        {
            SpawnInitial(nodes);
            return;
        }

        _viewModel.NotifyTurnDisplayReady(false);
        _pendingShifts.Enqueue(nodes);
        ProcessNextIfIdle();
    }

    void ProcessNextIfIdle()
    {
        if (_isAnimating) return;
        if (_pendingShifts.Count == 0)
        {
            _viewModel.NotifyTurnDisplayReady(true);
            return;
        }

        _isAnimating = true;
        ShiftNodes(_pendingShifts.Dequeue());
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
        var shiftSequence = DOTween.Sequence();

        // 残りは1つ左のスロットへスライドしつつ、内容も最新のTurnNodeで更新する
        for (int i = 0; i < _instances.Count; i++)
        {
            _instances[i].Setup(nodes[i]);
            shiftSequence.Join(_instances[i].RectTransform.DOAnchorPos(_slotPositions[i], _shiftDuration).SetEase(_shiftEase));
        }

        // 末尾に新しいノードを追加し、末尾スロットへスライドインさせる
        int lastIndex = nodes.Count - 1;
        var newest = CreateNode(nodes[lastIndex], _spawnPosition);
        shiftSequence.Join(newest.RectTransform.DOAnchorPos(_slotPositions[lastIndex], _shiftDuration).SetEase(_shiftEase));
        _instances.Add(newest);

        // このシフト演出が完全に終わってから、キューに積まれている次のシフトを開始する
        shiftSequence.OnComplete(() =>
        {
            _isAnimating = false;
            ProcessNextIfIdle();
        });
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
