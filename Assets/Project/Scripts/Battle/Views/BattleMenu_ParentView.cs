using System.Collections.Generic;
using UnityEngine;
using R3;
using VContainer;

// アビリティリスト・敵ターゲットリストを、BattleMenu_ViewModelの値に合わせて数を同期(Instantiate/Destroy)する。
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

    readonly List<AbilitySelect_ChildView> _abilityInstances = new();
    readonly List<Target_ChildView> _enemyTargetInstances = new();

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
        for (int i = 0; i < _abilityInstances.Count; i++)
        {
            _abilityInstances[i].SetSelected(isAbilityFocused && i == abilityIndex);
        }

        int enemyTargetIndex = _viewModel.EnemyTargetCursorIndex.CurrentValue;
        for (int i = 0; i < _enemyTargetInstances.Count; i++)
        {
            _enemyTargetInstances[i].SetSelected(!isAbilityFocused && i == enemyTargetIndex);
        }
    }

    void UpdateAbilityElements(List<AbilitySelectElement> elements)
    {
        SyncInstanceCount(_abilityInstances, elements.Count, _abilityElementPrefab, _abilityListRoot, _abilityPositions);

        for (int i = 0; i < elements.Count; i++)
        {
            _abilityInstances[i].Setup(elements[i]);
        }

        UpdateSelection();
    }

    void UpdateEnemyTargetElements(List<TargetSelectElement> elements)
    {
        SyncInstanceCount(_enemyTargetInstances, elements.Count, _targetElementPrefab, _enemyTargetListRoot, _enemyTargetPositions);

        for (int i = 0; i < elements.Count; i++)
        {
            _enemyTargetInstances[i].Setup(elements[i]);
        }

        UpdateSelection();
    }

    // 要素のIndexは常に0始まりの連番のため、Dictionaryは使わずListの過不足をInstantiate/Destroyで足し引きするだけで同期できる
    void SyncInstanceCount<T>(List<T> instances, int targetCount, GameObject prefab, Transform root, List<Vector2> positions) where T : Component
    {
        while (instances.Count > targetCount)
        {
            int lastIndex = instances.Count - 1;
            if (instances[lastIndex] != null) Destroy(instances[lastIndex].gameObject);
            instances.RemoveAt(lastIndex);
        }

        while (instances.Count < targetCount)
        {
            instances.Add(CreateChildView<T>(prefab, root, positions, instances.Count));
        }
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
}
