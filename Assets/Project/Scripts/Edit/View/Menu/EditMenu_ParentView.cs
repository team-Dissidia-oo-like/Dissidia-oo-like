using System;
using System.Collections.Generic;
using R3;
using UnityEngine;
using VContainer;

public class EditMenu_ParentView : MonoBehaviour
{
    [SerializeField] List<ScreenRoot> _screenRoots = new List<ScreenRoot>();
    [SerializeField] List<MenuElementPosition> _elementPositions = new List<MenuElementPosition>();

    //画面ごとに index → ChildViewの実体 の対応表を持つ。4番の決定通り非アクティブな画面の分も保持し続ける
    readonly Dictionary<EditMenuType, Dictionary<int, ChildViewEntry>> _instances = new Dictionary<EditMenuType, Dictionary<int, ChildViewEntry>>();

    EditMenu_ViewModel _viewModel;
    EditMenuType _currentMenuType;

    [Inject]
    public void Construct(EditMenu_ViewModel editMenu_ViewModel)
    {
        _viewModel = editMenu_ViewModel;

        _viewModel.MenuType.Subscribe(menuType => ChangeScreen(menuType)).AddTo(this);

        //〇〇MenuObjectsはViewModel上で5つに分かれているためSubscribeも5つ必要だが、中身は共通メソッドに集約している
        _viewModel.MissionMenuObjects.Subscribe(pairs => UpdateElements(EditMenuType.MissionSelect, pairs)).AddTo(this);
        _viewModel.DifficultySelectMenuObjects.Subscribe(pairs => UpdateElements(EditMenuType.DifficultySelect, pairs)).AddTo(this);
        _viewModel.HomeMenuObjects.Subscribe(pairs => UpdateElements(EditMenuType.Home, pairs)).AddTo(this);
        _viewModel.CharacterSelectMenuObjects.Subscribe(pairs => UpdateElements(EditMenuType.CharacterSelect, pairs)).AddTo(this);
        _viewModel.EnemyInformationMenuObjects.Subscribe(pairs => UpdateElements(EditMenuType.EnemyInformation, pairs)).AddTo(this);

        _viewModel.CurorIndex.Subscribe(cursorIndex => UpdateSelection(cursorIndex)).AddTo(this);

        _viewModel.ScrollDirection.Subscribe(direction => UpdateScrollDirection(direction)).AddTo(this);
    }

    //5番のB案通り、選択状態はParentViewが一元管理する。
    //差分更新で選択中の要素が消えている可能性があるため、前回の選択を個別に追跡せず現在画面を毎回総なめする
    void UpdateSelection(int cursorIndex)
    {
        if (!_instances.TryGetValue(_currentMenuType, out Dictionary<int, ChildViewEntry> entries)) return;

        foreach (KeyValuePair<int, ChildViewEntry> entry in entries)
        {
            if (entry.Value.ChildView == null) continue;
            entry.Value.ChildView.SetSelected(entry.Key == cursorIndex);
        }
    }

    //#71の決定通り、スクロールモード中はEnemyInformationのChildViewへ押下方向を毎回転送する
    void UpdateScrollDirection(int direction)
    {
        if (!_instances.TryGetValue(EditMenuType.EnemyInformation, out Dictionary<int, ChildViewEntry> entries)) return;

        foreach (KeyValuePair<int, ChildViewEntry> entry in entries)
        {
            if (entry.Value.ChildView == null) continue;
            entry.Value.ChildView.SetScrollDirection(direction);
        }
    }

    //4番の決定通り、前画面はDestroyせずSetActiveで残す
    void ChangeScreen(EditMenuType menuType)
    {
        _currentMenuType = menuType;

        foreach (ScreenRoot screenRoot in _screenRoots)
        {
            if (screenRoot.Root == null) continue;
            screenRoot.Root.gameObject.SetActive(screenRoot.MenuType == menuType);
        }
    }

    //3番の決定通り差分更新する。5画面ともここに集約する
    void UpdateElements<T>(EditMenuType menuType, List<(T, GameObject)> elementObjectPairs) where T : IEditMenuElement
    {
        if (elementObjectPairs == null) return;

        Dictionary<int, ChildViewEntry> entries = GetEntries(menuType);
        var livingIndexes = new HashSet<int>();

        foreach ((T element, GameObject prefab) in elementObjectPairs)
        {
            int index = element._instanceIndex;
            livingIndexes.Add(index);

            //同じindexに同じプレハブ由来の実体が残っているなら作り直さずSetupだけやり直す
            if (entries.TryGetValue(index, out ChildViewEntry entry) && entry.Prefab == prefab)
            {
                if (entry.ChildView != null) entry.ChildView.Setup(element);
            }
            else
            {
                DestroyEntry(entries, index);
                entries[index] = CreateEntry(menuType, prefab, element);
            }
        }

        DestroyMissingEntries(entries, livingIndexes);

        //新しく生成した実体は非選択状態で始まるため、差分更新のたびに選択状態を貼り直す
        UpdateSelection(_viewModel.CurorIndex.CurrentValue);
    }

    void DestroyMissingEntries(Dictionary<int, ChildViewEntry> entries, HashSet<int> livingIndexes)
    {
        var missingIndexes = new List<int>();

        foreach (int index in entries.Keys)
        {
            if (!livingIndexes.Contains(index)) missingIndexes.Add(index);
        }

        foreach (int index in missingIndexes) DestroyEntry(entries, index);
    }

    Dictionary<int, ChildViewEntry> GetEntries(EditMenuType menuType)
    {
        if (!_instances.TryGetValue(menuType, out Dictionary<int, ChildViewEntry> entries))
        {
            entries = new Dictionary<int, ChildViewEntry>();
            _instances[menuType] = entries;
        }
        return entries;
    }

    //2番の決定通り、要素の中身はDIではなくSetupで渡す
    ChildViewEntry CreateEntry(EditMenuType menuType, GameObject prefab, IEditMenuElement element)
    {
        GameObject instance = Instantiate(prefab, GetRoot(menuType));

        RectTransform rectTransform = instance.GetComponent<RectTransform>();
        if (rectTransform == null) Debug.LogError($"{prefab.name} にRectTransformがアタッチされていません");
        else rectTransform.anchoredPosition = GetPosition(menuType, element._instanceIndex);

        EditMenu_ChildView childView = instance.GetComponent<EditMenu_ChildView>();

        if (childView == null) Debug.LogError($"{prefab.name} にEditMenu_ChildViewがアタッチされていません");
        else childView.Setup(element);

        return new ChildViewEntry(instance, childView, prefab);
    }

    void DestroyEntry(Dictionary<int, ChildViewEntry> entries, int index)
    {
        if (!entries.TryGetValue(index, out ChildViewEntry entry)) return;

        Destroy(entry.Instance);
        entries.Remove(index);
    }

    Transform GetRoot(EditMenuType menuType)
    {
        foreach (ScreenRoot screenRoot in _screenRoots)
        {
            if (screenRoot.MenuType == menuType) return screenRoot.Root;
        }

        Debug.LogError($"MenuType: {menuType} に対応するScreenRootが設定されていません");
        return null;
    }

    Vector2 GetPosition(EditMenuType menuType, int index)
    {
        foreach (MenuElementPosition elementPosition in _elementPositions)
        {
            if (elementPosition.MenuType == menuType) return elementPosition.GetPosition(index);
        }

        Debug.LogError($"MenuType: {menuType} に対応するMenuElementPositionが設定されていません");
        return Vector2.zero;
    }
}

//Instantiateした1要素分の実体。Prefabは差分更新時に作り直しが必要かの判定に使う
public class ChildViewEntry
{
    public GameObject Instance { get; }
    public EditMenu_ChildView ChildView { get; }
    public GameObject Prefab { get; }

    public ChildViewEntry(GameObject instance, EditMenu_ChildView childView, GameObject prefab)
    {
        Instance = instance;
        ChildView = childView;
        Prefab = prefab;
    }
}

[Serializable]
public class ScreenRoot
{
    [SerializeField] EditMenuType _menuType;
    [SerializeField] Transform _root;

    public EditMenuType MenuType => _menuType;
    public Transform Root => _root;
}

//MenuTypeごとにIndex(=_instanceIndex)順で並べた座標。動的計算はせず、Inspectorで入れた初期値をそのまま参照する
[Serializable]
public class MenuElementPosition
{
    [SerializeField] EditMenuType _menuType;
    [SerializeField] List<Vector2> _anchoredPositions;

    public EditMenuType MenuType => _menuType;
    public Vector2 GetPosition(int index) => _anchoredPositions[index];
}
