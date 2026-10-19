using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using R3;
using VContainer;

// アビリティリストを、BattleMenu_ViewModelの値に合わせて表示/非表示(Instantiate/Destroy)する。
// 要素数は「0件(非表示)」⇔「actor.Abilities.Count件(表示)」の2値でしか切り替わらない前提のため、
// 表示演出(スライドイン)/非表示演出(スライドアウト)のどちらかとして扱う。等速で動き、目的地に着いたら停止する。
// 非表示演出では、選択されたアビリティだけその場に残り、それ以外は即座にスライドアウトする。
// 選択されたアビリティも、一定時間経過後に同じようにスライドアウトする。
// 選択状態(SetSelected)はEdit側と同様、ParentViewが一元管理する。
// ターゲットカーソル(_enemyTargetCursor)は、フィールド上の選択中の敵オブジェクトの位置に重ねて表示する。
// アビリティリストのように候補ごとに複数生成する一覧ではなく、シーンにあらかじめ1つだけ配置しておいたインスタンスを
// SetActiveで表示/非表示し、選択が変わるたびにMoveToで位置を合わせ直すだけにする(継続追従はしない)。
// 表示可否はアビリティリストのスライドインアニメーションが完了しているか否かで判定し(スライドアウト中・完了前は非表示)、
// IsSelectingAlly(State B)であっても非表示にはしない。
// 味方ターゲット選択(SingleAlly)に対応する表示は今回未実装。
// 詳細説明の吹き出し(_abilityDetailWindow)もターゲットカーソルと同様にシーンへ1つだけ配置し、
// IsShowingAbilityDetailとスライドイン完了の両方を満たす間だけ、選択中のアビリティパネルの横に表示する。
public class BattleMenu_ParentView : MonoBehaviour
{
    [SerializeField] Transform _abilityListRoot;
    [SerializeField] GameObject _abilityElementPrefab;
    [SerializeField] List<Vector2> _abilityPositions;
    [SerializeField] Vector2 _slideOffset; // 表示/非表示演出で、本来位置からどれだけずらした位置を開始/終了地点にするか
    [SerializeField] float _showDuration;
    [SerializeField] float _hideDuration;
    [SerializeField] float _selectedAbilityHideDelay; // 選択されたアビリティが、残り続けてからスライドアウトを始めるまでの待機時間(秒)

    [SerializeField] Target_ChildView _enemyTargetCursor; // シーンにあらかじめ1つだけ配置しておいたターゲットカーソル(Instantiate/Destroyはしない)
    [SerializeField] RectTransform _canvasRectTransform; // ターゲットカーソルの位置計算に使うCanvasのRectTransform
    [SerializeField] Camera _worldCamera; // ワールド→スクリーン座標変換に使うカメラ
    [SerializeField] Vector3 _enemyTargetHeadOffset; // 敵オブジェクトのワールド座標からのオフセット

    [SerializeField] AbilityDetail_ChildView _abilityDetailWindow; // シーンにあらかじめ1つだけ配置しておいた詳細説明の吹き出し(Instantiate/Destroyはしない)
    [SerializeField] Vector2 _abilityDetailOffset; // 選択中のアビリティパネルの位置から、吹き出しのpivot(しっぽの先端)をどれだけずらすか

    BattleMenu_ViewModel _viewModel;
    FieldCharacter_ParentView _fieldCharacterParentView;

    readonly List<AbilitySelect_ChildView> _abilityInstances = new();

    // trueになるのはスライドインアニメーション完了時のみ。スライドアウト開始時に即falseへ戻す
    bool _isAbilityMenuAnimationFinished;

    [Inject]
    public void Construct(BattleMenu_ViewModel viewModel, FieldCharacter_ParentView fieldCharacterParentView)
    {
        _viewModel = viewModel;
        _fieldCharacterParentView = fieldCharacterParentView;

        _viewModel.AbilitySelectElements.Subscribe(UpdateAbilityElements).AddTo(this);

        _viewModel.AbilityCursorIndex.Subscribe(_ =>
        {
            UpdateSelection();
            UpdateAbilityDetail();
        }).AddTo(this);
        _viewModel.IsShowingAbilityDetail.Subscribe(_ => UpdateAbilityDetail()).AddTo(this);

        _viewModel.EnemyTargetSelectElements.Subscribe(_ => UpdateEnemyTargetCursor()).AddTo(this);
        _viewModel.EnemyTargetCursorIndex.Subscribe(_ => UpdateEnemyTargetCursor()).AddTo(this);
    }

    // 差分更新のたびに選択中の要素が入れ替わっている可能性があるため、前回の選択を個別に追跡せず毎回全項目を塗り直す
    void UpdateSelection()
    {
        int abilityIndex = _viewModel.AbilityCursorIndex.CurrentValue;
        for (int i = 0; i < _abilityInstances.Count; i++)
        {
            _abilityInstances[i].SetSelected(i == abilityIndex);
        }
    }

    void UpdateAbilityElements(List<AbilitySelectElement> elements)
    {
        if (elements.Count == 0)
        {
            HideAbilityElements();
            return;
        }

        if (_abilityInstances.Count == 0)
        {
            ShowAbilityElements(elements);
            return;
        }

        // 表示中に要素の中身だけが変わるケース(0件を経由しない更新)は現状発生しない想定のため、演出無しで塗り直すだけに留める
        for (int i = 0; i < elements.Count && i < _abilityInstances.Count; i++)
        {
            _abilityInstances[i].Setup(elements[i]);
        }
        UpdateSelection();
    }

    void ShowAbilityElements(List<AbilitySelectElement> elements)
    {
        var sequence = DOTween.Sequence();

        for (int i = 0; i < elements.Count; i++)
        {
            var instance = CreateAbilityChildView();
            instance.Setup(elements[i]);
            _abilityInstances.Add(instance);

            if (i >= _abilityPositions.Count) continue;

            var targetPosition = _abilityPositions[i];
            instance.RectTransform.anchoredPosition = targetPosition + _slideOffset;

            sequence.Join(instance.RectTransform.DOAnchorPos(targetPosition, _showDuration).SetEase(Ease.Linear));
        }

        sequence.OnComplete(() =>
        {
            _isAbilityMenuAnimationFinished = true;
            UpdateEnemyTargetCursor();
            UpdateAbilityDetail();
        });

        UpdateSelection();
    }

    void HideAbilityElements()
    {
        var instances = new List<AbilitySelect_ChildView>(_abilityInstances);
        _abilityInstances.Clear();

        var confirmedAbility = _viewModel.LastConfirmedAbility;

        // 直前のカーソルリセット(BattleCursorSystemがAbilitySelectElementsのクリアに反応して0へ戻す)により
        // UpdateSelectionが古いインデックスで塗り直されている可能性があるため、選択状態をアビリティの同一性で再度確定させる
        bool hasSelectedInstance = instances.Exists(inst => inst.Ability == confirmedAbility);
        if (hasSelectedInstance) _viewModel.NotifyAbilityMenuHidden(false);

        for (int i = 0; i < instances.Count; i++)
        {
            var instance = instances[i];
            bool isSelected = instance.Ability == confirmedAbility;
            instance.SetSelected(isSelected);
            HideInstance(instance, i, isSelected ? _selectedAbilityHideDelay : 0f, isSelected);
        }

        // 選択されたアビリティのオブジェクトがスライドアウトを開始するタイミング(HideInstanceのisSelected分岐、OnStart)で
        // ターゲットカーソルも非表示にする。選択されたインスタンスが無い場合(通常発生しない想定)は、
        // 待つ対象が無いためここで即座に非表示にする
        if (!hasSelectedInstance) HideEnemyTargetCursor();
    }

    // 対象のインスタンスをdelay秒待ってから本来位置+_slideOffsetへスライドアウトさせ、完了後に破棄する。
    // isSelectedの場合、delay経過後スライドが始まる瞬間(OnStart)でターゲットカーソルを非表示にし、
    // 退場が完了したタイミング(OnComplete)でNotifyAbilityMenuHidden(true)を通知する。
    void HideInstance(AbilitySelect_ChildView instance, int index, float delay, bool isSelected)
    {
        var basePosition = index < _abilityPositions.Count ? _abilityPositions[index] : instance.RectTransform.anchoredPosition;

        var tween = instance.RectTransform.DOAnchorPos(basePosition + _slideOffset, _hideDuration)
            .SetEase(Ease.Linear)
            .SetDelay(delay);

        if (isSelected) tween.OnStart(HideEnemyTargetCursor);

        tween.OnComplete(() =>
        {
            if (instance != null) Destroy(instance.gameObject);
            if (isSelected) _viewModel.NotifyAbilityMenuHidden(true);
        });
    }

    void HideEnemyTargetCursor()
    {
        _isAbilityMenuAnimationFinished = false;
        UpdateEnemyTargetCursor();
        UpdateAbilityDetail();
    }

    // 詳細説明の吹き出しは、IsShowingAbilityDetailがtrueかつスライドイン完了後(スライドアウト中でない)のときだけ表示する。
    // 表示中は選択中のアビリティパネルの位置へ合わせ、文面もそのアビリティのものに差し替える
    void UpdateAbilityDetail()
    {
        int abilityIndex = _viewModel.AbilityCursorIndex.CurrentValue;
        bool canShow = _viewModel.IsShowingAbilityDetail.CurrentValue
            && _isAbilityMenuAnimationFinished
            && abilityIndex >= 0 && abilityIndex < _abilityInstances.Count;

        if (!canShow)
        {
            _abilityDetailWindow.gameObject.SetActive(false);
            return;
        }

        var panel = _abilityInstances[abilityIndex];
        _abilityDetailWindow.Setup(panel.Ability);

        // 吹き出しはアビリティパネルと別の親に置いてもよいよう、ワールド座標でパネルに重ねてから親基準のオフセットを足す
        var windowRect = _abilityDetailWindow.RectTransform;
        windowRect.position = panel.RectTransform.position;
        windowRect.anchoredPosition += _abilityDetailOffset;

        // アビリティパネルと同じ親に置いた場合、後からInstantiateされたパネルの下に隠れないよう最前面へ移す
        windowRect.SetAsLastSibling();
        _abilityDetailWindow.gameObject.SetActive(true);
    }

    // アビリティリストのスライドイン完了前・スライドアウト中はターゲットカーソルも非表示にする
    // (IsSelectingAlly=State B中であっても非表示にはしない)。
    // 表示中は、選択中の敵のTransformをFieldCharacter_ParentViewで解決し、その位置へMoveToで合わせ直す。
    void UpdateEnemyTargetCursor()
    {
        if (!_isAbilityMenuAnimationFinished)
        {
            _enemyTargetCursor.gameObject.SetActive(false);
            return;
        }

        _enemyTargetCursor.gameObject.SetActive(true);

        var elements = _viewModel.EnemyTargetSelectElements.CurrentValue;
        int cursorIndex = _viewModel.EnemyTargetCursorIndex.CurrentValue;
        var element = elements.FirstOrDefault(e => e.Index == cursorIndex);
        if (element == null) return;

        if (!_fieldCharacterParentView.TryGetTransform(element.Target, out var transform))
        {
            Debug.LogError($"{nameof(BattleMenu_ParentView)}: {element.Target.Name} に対応するTransformが見つかりません。");
            return;
        }

        _enemyTargetCursor.MoveTo(transform.position + _enemyTargetHeadOffset, _worldCamera, _canvasRectTransform);
    }

    AbilitySelect_ChildView CreateAbilityChildView()
    {
        var instance = Instantiate(_abilityElementPrefab, _abilityListRoot);

        var childView = instance.GetComponent<AbilitySelect_ChildView>();
        if (childView == null) Debug.LogError($"{_abilityElementPrefab.name} にAbilitySelect_ChildViewがアタッチされていません");

        return childView;
    }
}
