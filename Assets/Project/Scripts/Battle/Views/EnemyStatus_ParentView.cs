using System.Collections.Generic;
using R3;
using UnityEngine;
using VContainer;

// EnemyStatus_ViewModel.Enemiesを元に、敵情報パネル(名前+ID+HPバー)を初期化時に1回だけ生成する。
// 各パネルは敵の3Dオブジェクト(FieldCharacter_ParentViewが生成)の頭上に追従表示する。
// 配置(FieldCharacter_ParentView)が完了するまで敵の実体Transformが存在しないため、
// 追従先の設定は戦闘開始演出完了(IsIntroFinished)後に行う。
public class EnemyStatus_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素の親(EnemyStatusList CanvasのRoot)
    [SerializeField] GameObject _nodePrefab; // 1要素分(名前+ID+HPバー)のプレハブ
    [SerializeField] CanvasGroup _canvasGroup; // 戦闘開始演出が完了するまで非表示にしておくためのCanvasGroup(初期値はalpha:0)
    [SerializeField] Vector3 _headOffset = new(0, 1.5f, 0); // 敵オブジェクトのワールド座標からの頭上オフセット

    readonly List<EnemyStatus_ChildView> _childViews = new();
    FieldCharacter_ParentView _fieldCharacterParentView;

    [Inject]
    public void Construct(EnemyStatus_ViewModel viewModel, BattleIntro_ViewModel battleIntroViewModel, FieldCharacter_ParentView fieldCharacterParentView, HpStopperReleaseNoticeState hpStopperReleaseNoticeState, StatusEffectDisplay_ViewModel statusEffectDisplayViewModel)
    {
        _fieldCharacterParentView = fieldCharacterParentView;

        foreach (var enemy in viewModel.Enemies)
        {
            _childViews.Add(CreateNode(enemy, statusEffectDisplayViewModel));
        }

        battleIntroViewModel.IsIntroFinished.Subscribe(OnIntroFinished).AddTo(this);

        // いずれかの敵のHPストッパーが解除されたタイミングで、全敵ぶんStoperLineの表示を更新する
        // (CommitPendingReleasesは通知要求より前に全キャラクターへ反映済みのため、解除された当人以外の
        // 敵の表示更新もこの1回で正しく行える)
        hpStopperReleaseNoticeState.OnNoticeRequested.Subscribe(_ => RefreshStopperLines()).AddTo(this);
    }

    void RefreshStopperLines()
    {
        foreach (var childView in _childViews)
        {
            if (childView == null) continue;
            childView.RefreshStopperLine();
        }
    }

    // 戦闘開始演出(FieldCharacter_ParentView)の完了通知を受けて、追従先を設定してから表示する
    void OnIntroFinished(bool isFinished)
    {
        if (!isFinished) return;

        var targets = _fieldCharacterParentView.EnemyTransforms;
        if (targets.Count < _childViews.Count)
        {
            Debug.LogError($"{nameof(EnemyStatus_ParentView)}: FieldCharacter_ParentView.EnemyTransformsが{targets.Count}件しかありません({_childViews.Count}件必要です)。");
            return;
        }

        var canvasRectTransform = (RectTransform)_nodeRoot;
        for (int i = 0; i < _childViews.Count; i++)
        {
            if (_childViews[i] == null) continue;
            _childViews[i].SetTrackingTarget(targets[i], canvasRectTransform, Camera.main, _headOffset);
        }

        _canvasGroup.alpha = 1f;
        _canvasGroup.interactable = true;
        _canvasGroup.blocksRaycasts = true;
    }

    EnemyStatus_ChildView CreateNode(CharacterStatus enemy, StatusEffectDisplay_ViewModel statusEffectDisplayViewModel)
    {
        var instance = Instantiate(_nodePrefab, _nodeRoot);

        var childView = instance.GetComponent<EnemyStatus_ChildView>();
        if (childView == null) Debug.LogError($"{_nodePrefab.name} にEnemyStatus_ChildViewがアタッチされていません");
        else
        {
            childView.Setup(enemy);
            childView.BindStatusEffects(statusEffectDisplayViewModel.ObserveEffects(enemy.Id));
        }

        return childView;
    }
}
