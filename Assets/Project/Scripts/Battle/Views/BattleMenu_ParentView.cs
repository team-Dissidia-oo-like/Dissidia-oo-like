using System.Collections.Generic;
using UnityEngine;
using R3;
using VContainer;

// アビリティリスト・敵ターゲットリストを、BattleMenu_ViewModelの値に合わせて差分更新(Instantiate/Destroy)する。
// 選択状態(SetSelected)はEdit側と同様、ParentViewが一元管理する。
// 味方ターゲット選択(SingleAlly)に対応する表示は今回未実装。
public class BattleMenu_ParentView : MonoBehaviour
{
    [SerializeField] Transform _abilityListRoot;
    [SerializeField] Transform _enemyTargetListRoot;
    [SerializeField] GameObject _abilityElementPrefab;
    [SerializeField] GameObject _targetElementPrefab;
    [SerializeField] List<Vector2> _abilityPositions;
    [SerializeField] List<Vector2> _enemyTargetPositions;

    BattleMenu_ViewModel _viewModel;

    readonly Dictionary<int, AbilitySelect_ChildView> _abilityInstances = new();
    readonly Dictionary<int, Target_ChildView> _enemyTargetInstances = new();

    [Inject]
    public void Construct(BattleMenu_ViewModel viewModel)
    {
        _viewModel = viewModel;

        _viewModel.AbilitySelectElements.Subscribe(UpdateAbilityElements).AddTo(this);
        _viewModel.EnemyTargetSelectElements.Subscribe(UpdateEnemyTargetElements).AddTo(this);

        _viewModel.Focus.Subscribe(_ => UpdateSelection()).AddTo(this);
        _viewModel.AbilityCursorIndex.Subscribe(_ => UpdateSelection()).AddTo(this);
        _viewModel.EnemyTargetCursorIndex.Subscribe(_ => UpdateSelection()).AddTo(this);
    }

    // 差分更新のたびに選択中の要素が入れ替わっている可能性があるため、前回の選択を個別に追跡せず毎回全項目を塗り直す
    void UpdateSelection()
    {
        bool isAbilityFocused = _viewModel.Focus.CurrentValue == BattleMenuFocus.Ability;

        int abilityIndex = _viewModel.AbilityCursorIndex.CurrentValue;
        foreach (var pair in _abilityInstances)
        {
            pair.Value.SetSelected(isAbilityFocused && pair.Key == abilityIndex);
        }

        int enemyTargetIndex = _viewModel.EnemyTargetCursorIndex.CurrentValue;
        foreach (var pair in _enemyTargetInstances)
        {
            pair.Value.SetSelected(!isAbilityFocused && pair.Key == enemyTargetIndex);
        }
    }

    void UpdateAbilityElements(List<AbilitySelectElement> elements)
    {
        var livingIndexes = new HashSet<int>();

        foreach (var element in elements)
        {
            livingIndexes.Add(element.Index);

            if (!_abilityInstances.TryGetValue(element.Index, out var childView))
            {
                childView = CreateChildView<AbilitySelect_ChildView>(_abilityElementPrefab, _abilityListRoot, _abilityPositions, element.Index);
                _abilityInstances[element.Index] = childView;
            }

            childView.Setup(element);
        }

        RemoveMissing(_abilityInstances, livingIndexes);
        UpdateSelection();
    }

    void UpdateEnemyTargetElements(List<TargetSelectElement> elements)
    {
        var livingIndexes = new HashSet<int>();

        foreach (var element in elements)
        {
            livingIndexes.Add(element.Index);

            if (!_enemyTargetInstances.TryGetValue(element.Index, out var childView))
            {
                childView = CreateChildView<Target_ChildView>(_targetElementPrefab, _enemyTargetListRoot, _enemyTargetPositions, element.Index);
                _enemyTargetInstances[element.Index] = childView;
            }

            childView.Setup(element);
        }

        RemoveMissing(_enemyTargetInstances, livingIndexes);
        UpdateSelection();
    }

    T CreateChildView<T>(GameObject prefab, Transform root, List<Vector2> positions, int index) where T : Component
    {
        var instance = Instantiate(prefab, root);

        var rectTransform = instance.GetComponent<RectTransform>();
        if (rectTransform == null) Debug.LogError($"{prefab.name} にRectTransformがアタッチされていません");
        else if (index < positions.Count) rectTransform.anchoredPosition = positions[index];

        var childView = instance.GetComponent<T>();
        if (childView == null) Debug.LogError($"{prefab.name} に{typeof(T).Name}がアタッチされていません");

        return childView;
    }

    static void RemoveMissing<T>(Dictionary<int, T> instances, HashSet<int> livingIndexes) where T : Component
    {
        var missingIndexes = new List<int>();
        foreach (var index in instances.Keys)
        {
            if (!livingIndexes.Contains(index)) missingIndexes.Add(index);
        }

        foreach (var index in missingIndexes)
        {
            if (instances[index] != null) Destroy(instances[index].gameObject);
            instances.Remove(index);
        }
    }
}
