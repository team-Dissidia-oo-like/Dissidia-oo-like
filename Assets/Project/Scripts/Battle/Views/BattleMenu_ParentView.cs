using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using R3;
using VContainer;

// アビリティリストを、BattleMenu_ViewModelの値に合わせて表示/非表示(Instantiate/Destroy)する。
// 要素数は「0件(非表示)」⇔「actor.Abilities.Count件(表示)」の2値でしか切り替わらない前提のため、
// 表示演出(スライドイン+フェードイン)/非表示演出(スライドアウト+フェードアウト)のどちらかとして扱う。
// 選択状態(SetSelected)はEdit側と同様、ParentViewが一元管理する。
// 敵ターゲットカーソル(敵オブジェクトのフィールド配置が前提)・味方ターゲット選択(SingleAlly)に対応する表示は今回未実装。
public class BattleMenu_ParentView : MonoBehaviour
{
    [SerializeField] Transform _abilityListRoot;
    [SerializeField] GameObject _abilityElementPrefab;
    [SerializeField] List<Vector2> _abilityPositions;
    [SerializeField] Vector2 _slideOffset; // 表示/非表示演出で、本来位置からどれだけずらした位置を開始/終了地点にするか
    [SerializeField] float _showDuration;
    [SerializeField] Ease _showEase = Ease.OutQuad;
    [SerializeField] float _hideDuration;
    [SerializeField] Ease _hideEase = Ease.InQuad;

    BattleMenu_ViewModel _viewModel;

    readonly List<AbilitySelect_ChildView> _abilityInstances = new();

    [Inject]
    public void Construct(BattleMenu_ViewModel viewModel)
    {
        _viewModel = viewModel;

        _viewModel.AbilitySelectElements.Subscribe(UpdateAbilityElements).AddTo(this);

        _viewModel.Focus.Subscribe(_ => UpdateSelection()).AddTo(this);
        _viewModel.AbilityCursorIndex.Subscribe(_ => UpdateSelection()).AddTo(this);
    }

    // 差分更新のたびに選択中の要素が入れ替わっている可能性があるため、前回の選択を個別に追跡せず毎回全項目を塗り直す
    void UpdateSelection()
    {
        bool isAbilityFocused = _viewModel.Focus.CurrentValue == BattleMenuFocus.Ability;

        int abilityIndex = _viewModel.AbilityCursorIndex.CurrentValue;
        for (int i = 0; i < _abilityInstances.Count; i++)
        {
            _abilityInstances[i].SetSelected(isAbilityFocused && i == abilityIndex);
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
            instance.SetAlpha(0f);

            sequence.Join(instance.RectTransform.DOAnchorPos(targetPosition, _showDuration).SetEase(_showEase));
            instance.JoinFade(sequence, 1f, _showDuration);
        }

        UpdateSelection();
    }

    void HideAbilityElements()
    {
        var instances = new List<AbilitySelect_ChildView>(_abilityInstances);
        _abilityInstances.Clear();

        if (instances.Count == 0) return;

        var sequence = DOTween.Sequence();

        for (int i = 0; i < instances.Count; i++)
        {
            var instance = instances[i];
            var basePosition = i < _abilityPositions.Count ? _abilityPositions[i] : instance.RectTransform.anchoredPosition;

            sequence.Join(instance.RectTransform.DOAnchorPos(basePosition + _slideOffset, _hideDuration).SetEase(_hideEase));
            instance.JoinFade(sequence, 0f, _hideDuration);
        }

        sequence.OnComplete(() =>
        {
            foreach (var instance in instances)
            {
                if (instance != null) Destroy(instance.gameObject);
            }
        });
    }

    AbilitySelect_ChildView CreateAbilityChildView()
    {
        var instance = Instantiate(_abilityElementPrefab, _abilityListRoot);

        var childView = instance.GetComponent<AbilitySelect_ChildView>();
        if (childView == null) Debug.LogError($"{_abilityElementPrefab.name} にAbilitySelect_ChildViewがアタッチされていません");

        return childView;
    }
}
