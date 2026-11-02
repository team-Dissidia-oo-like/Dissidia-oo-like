using System;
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
//
// 手番の途中でアビリティにより行動順が変わった(行動順遅延)ときは、UpcomingOrderChangedを受けて、
// 同じキャラのアイコンを新しい並びのスロットへスライドさせる(OnOrderChanged)。窓から押し出されるアイコンは退場させ、
// 新しく窓に入るアイコンは末尾のスロットへスライドインする。これは見た目だけの並び替えで、正式な更新は従来どおり次のEndTurnのシフトで行う。
//
// 上記のUpcomingTurns経由の更新とは別に、各ノード(TurnNode_ChildView)がActorDiedを発火した場合は
// OnActorDiedが即座にそのノードだけを退場させ、後続を詰める(#106)。これはUpcomingTurns自体の
// 再計算を待たない見た目上の近似的な詰め直しであり、正式な並び順は次のEndTurnで補正される。
public class Turn_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot;
    [SerializeField] GameObject _nodePrefab;
    [SerializeField] List<Vector2> _slotPositions; // index 0 = 直近の手番 … 末尾 = 一番先の予測
    [SerializeField] Vector2 _spawnPosition; // 新規ノードが末尾スロットへスライドインしてくる開始位置
    [SerializeField] float _shiftDuration;
    [SerializeField] Ease _shiftEase = Ease.OutQuad;
    [SerializeField] float _exitScale; // 消化ノードが拡大していく目標スケール(ノードの基準の大きさ(プレハブのスケール)に対する倍率)
    [SerializeField] float _exitDuration;
    [SerializeField] CanvasGroup _canvasGroup; // 戦闘開始演出が完了するまで非表示にしておくためのCanvasGroup(初期値はalpha:0)
    [SerializeField] float _totalDamagePopupExitDelay = 1.5f; // 合計ダメージポップアップが消滅してから退場アニメーションを開始するまでの追加待機秒数

    Turn_ViewModel _viewModel;
    TotalDamagePopupState _totalDamagePopupState;
    bool _isInitialized;
    bool _isAnimating;

    readonly List<TurnNode_ChildView> _instances = new();
    readonly Queue<IReadOnlyList<TurnNode>> _pendingShifts = new();

    [Inject]
    public void Construct(Turn_ViewModel viewModel, BattleIntro_ViewModel battleIntroViewModel, TotalDamagePopupState totalDamagePopupState)
    {
        _viewModel = viewModel;
        _totalDamagePopupState = totalDamagePopupState;

        _viewModel.UpcomingTurns.Subscribe(UpdateNodes).AddTo(this);
        _viewModel.UpcomingOrderChanged.Subscribe(OnOrderChanged).AddTo(this);
        _viewModel.ExtraTurnActor.Subscribe(UpdateExtraTurnMark).AddTo(this);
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

    // 追加ターン中は、手番がまだ終わっていない先頭ノード(本人)に印を出す。追加ターンが終われば、すべてのノードから外す。
    // 先頭ノードは手番の終わり(EndTurn)の消化まで残るので、ノードを入れ替えずに印だけ出し入れすればよい(D-223)
    void UpdateExtraTurnMark(CharacterStatus extraTurnActor)
    {
        for (int i = 0; i < _instances.Count; i++)
        {
            _instances[i].SetExtraTurnMark(extraTurnActor != null && i == 0);
        }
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

    // 手番の途中で行動順が変わったとき、アイコンを新しい並びへスライドさせる。
    // 新しい並びの各ノードに、同じキャラの(まだ使っていない)アイコンを前から順に対応づける。
    // 対応するアイコンが無いノードは末尾のスロットへ新しく出し、使われなかったアイコンは退場させる。
    // シフト演出や他の並び替えの最中に届いた場合は何もしない(次のEndTurnのシフトが最新の並びで内容を更新する)
    void OnOrderChanged(IReadOnlyList<TurnNode> nodes)
    {
        if (!_isInitialized || _isAnimating) return;
        if (nodes.Count > _slotPositions.Count) return;

        _isAnimating = true;

        var remaining = new List<TurnNode_ChildView>(_instances);
        var reordered = new List<TurnNode_ChildView>(nodes.Count);
        var sequence = DOTween.Sequence();
        for (int i = 0; i < nodes.Count; i++)
        {
            int matchIndex = remaining.FindIndex(view => view.Actor == nodes[i].Actor);
            TurnNode_ChildView view;
            if (matchIndex >= 0)
            {
                view = remaining[matchIndex];
                remaining.RemoveAt(matchIndex);
                view.Setup(nodes[i]);
            }
            else
            {
                view = CreateNode(nodes[i], _spawnPosition);
            }
            reordered.Add(view);
            sequence.Join(view.RectTransform.DOAnchorPos(_slotPositions[i], _shiftDuration).SetEase(_shiftEase));
        }

        // 窓から押し出されたアイコンは、ターン消化と同じ退場演出で消す
        foreach (var leftover in remaining)
        {
            var exitSequence = BuildExitSequence(leftover);
            exitSequence.OnComplete(() => Destroy(leftover.gameObject));
        }

        _instances.Clear();
        _instances.AddRange(reordered);

        sequence.SetLink(gameObject).OnComplete(() =>
        {
            _isAnimating = false;
            ProcessNextIfIdle();
        });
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

        // 終了時合計ダメージポップアップ(DamagePopup_View)がまだ表示中の間は、退場アニメーションの開始を待つ。
        // 両者は同じAbilityMotionState.OnMotionFinishedを起点に走るため、待たないとポップアップの表示中に
        // ターンアイコンが先に消えてしまう(#134)。消滅した瞬間も間が詰まって見えるため、
        // さらに_totalDamagePopupExitDelay秒空けてから開始する
        if (_totalDamagePopupState.IsVisible.CurrentValue)
        {
            IDisposable subscription = null;
            subscription = _totalDamagePopupState.IsVisible.Subscribe(isVisible =>
            {
                if (isVisible) return;
                subscription?.Dispose();
                DOVirtual.DelayedCall(_totalDamagePopupExitDelay, () => StartExit(exiting, nodes)).SetLink(gameObject);
            });
            // TotalDamagePopupStateはBattleLifetimeScopeのSingletonでこのViewより長生きしうるため、
            // 発火前にこのGameObjectが破棄された場合(シーン遷移・戦闘離脱等)に購読が残り続け、
            // 破棄済みのexiting/thisに対してコールバックが発火するのを防ぐ
            subscription.AddTo(this);
            return;
        }

        StartExit(exiting, nodes);
    }

    void StartExit(TurnNode_ChildView exiting, IReadOnlyList<TurnNode> nodes)
    {
        var exitSequence = BuildExitSequence(exiting);
        exitSequence.OnComplete(() =>
        {
            Destroy(exiting.gameObject);
            ShiftRemainingAndSpawnNewest(nodes);
        });
    }

    // ターン消化時の退場演出(拡大+フェードアウト)を組み立てる。ShiftNodes(通常の消化)と
    // OnActorDied(戦闘不能による即時退場)の両方から、同じ見た目を再生するために共有する
    Sequence BuildExitSequence(TurnNode_ChildView view)
    {
        var sequence = DOTween.Sequence().Join(view.RectTransform.DOScale(view.BaseScale * _exitScale, _exitDuration));
        view.JoinFadeOut(sequence, _exitDuration);
        return sequence;
    }

    // 担当キャラが戦闘不能になった瞬間に呼ばれる(CreateNodeで購読)。ターン消化時と同じ退場アニメーションを
    // 再生した後、このノードだけをその場で除去して後続を1枠ずつ左へ詰める。詰め直した後の並び順は
    // 次のEndTurnでUpcomingTurnsが再計算されるまでの近似値だが、戦闘不能キャラが実際に行動することは
    // TurnOrderCalculator側で保証済みのため、見た目上の順序に多少の誤差があっても実害はない
    void OnActorDied(TurnNode_ChildView view)
    {
        var exitSequence = BuildExitSequence(view);
        exitSequence.OnComplete(() => RemoveAndCloseGap(view));
    }

    void RemoveAndCloseGap(TurnNode_ChildView view)
    {
        int index = _instances.IndexOf(view);
        if (index < 0) return; // 通常のシフト処理で既に除去済み

        _instances.RemoveAt(index);
        Destroy(view.gameObject);

        for (int i = index; i < _instances.Count; i++)
        {
            _instances[i].RectTransform.DOAnchorPos(_slotPositions[i], _shiftDuration).SetEase(_shiftEase);
        }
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

        // 末尾に不足している分だけ新しいノードを追加し、それぞれの末尾スロットへスライドインさせる。
        // 通常は1件だが、戦闘不能による即時除去(OnActorDied)で事前に_instancesが減っている場合は複数件になる
        for (int i = _instances.Count; i < nodes.Count; i++)
        {
            var newest = CreateNode(nodes[i], _spawnPosition);
            shiftSequence.Join(newest.RectTransform.DOAnchorPos(_slotPositions[i], _shiftDuration).SetEase(_shiftEase));
            _instances.Add(newest);
        }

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
        if (childView == null)
        {
            Debug.LogError($"{_nodePrefab.name} にTurnNode_ChildViewがアタッチされていません");
        }
        else
        {
            childView.Setup(node);
            childView.ActorDied += () => OnActorDied(childView);
        }

        return childView;
    }
}
