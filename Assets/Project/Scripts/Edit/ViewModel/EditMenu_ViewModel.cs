using System;
using System.Collections.Generic;
using UnityEngine;
using R3;

public class EditMenu_ViewModel
{
    public EditMenu_ViewModel(
        EditMenuManager editMenuManager,
        EditUiManager editUiManager,
        EditCursorSystem editCursorSystem
    )
    {

        // --- EditCursorSystem ---
        MenuType = editCursorSystem.CurrentCursorType.ToReadOnlyReactiveProperty();
        CurorIndex = editCursorSystem.CursorIndex.ToReadOnlyReactiveProperty();

        // --- EditUiManager / EditMenuManager ---
        //_editUiComponentsのロードが完了する前に各要素リストを購読すると、
        //DifficultySelectElementsのように読み込み完了を待たず即座に1回だけ確定する値では
        //空の_editUiComponentsを掴んだまま二度と更新されなくなる。
        //そのためIsLoadedUiComponentsがtrueになってから各要素リストの購読を開始する。
        editUiManager.IsLoadedUiComponents.Subscribe(isLoaded =>
        {
            if(!isLoaded) return;

            _editUiComponents = editUiManager._editUiComponents;

            editMenuManager.MissionSelectElements.Subscribe(missionSelectElements => _missionMenuObjects.Value = GetElementObjectPairs(missionSelectElements));

            editMenuManager.DifficultySelectElements.Subscribe(difficultySelectElements => _difficultySelectMenuObjects.Value = GetElementObjectPairs(difficultySelectElements));

            editMenuManager.HomeElements.Subscribe(homeElements => _homeMenuObjects.Value = GetElementObjectPairs(homeElements));

            editMenuManager.CharacterSelectElements.Subscribe(characterSelectElements => _characterSelectMenuObjects.Value = GetElementObjectPairs(characterSelectElements));

            editMenuManager.EnemyInformationElements.Subscribe(enemyInformationElements => _enemyInformationMenuObjects.Value = GetElementObjectPairs(enemyInformationElements));
        });

        IsSelectedInformation = editMenuManager.IsSelectedInformation.ToReadOnlyReactiveProperty();

        ScrollDirection = editCursorSystem.ScrollDirection.ToReadOnlyReactiveProperty();

    }

    public ReadOnlyReactiveProperty<EditMenuType> MenuType {get;}
    public ReadOnlyReactiveProperty<int> CurorIndex {get;}

    readonly ReactiveProperty<List<(MissionSelectElement, GameObject)>> _missionMenuObjects = new(new List<(MissionSelectElement, GameObject)>());
    public ReadOnlyReactiveProperty<List<(MissionSelectElement, GameObject)>> MissionMenuObjects => _missionMenuObjects;

    readonly ReactiveProperty<List<(DifficultySelectElement, GameObject)>> _difficultySelectMenuObjects = new(new List<(DifficultySelectElement, GameObject)>());
    public ReadOnlyReactiveProperty<List<(DifficultySelectElement, GameObject)>> DifficultySelectMenuObjects => _difficultySelectMenuObjects;

    readonly ReactiveProperty<List<(HomeElement, GameObject)>> _homeMenuObjects = new(new List<(HomeElement, GameObject)>());
    public ReadOnlyReactiveProperty<List<(HomeElement, GameObject)>> HomeMenuObjects => _homeMenuObjects;

    readonly ReactiveProperty<List<(CharacterSelectElement, GameObject)>> _characterSelectMenuObjects = new(new List<(CharacterSelectElement, GameObject)>());
    public ReadOnlyReactiveProperty<List<(CharacterSelectElement, GameObject)>> CharacterSelectMenuObjects => _characterSelectMenuObjects;

    readonly ReactiveProperty<List<(EnemyInformationElement, GameObject)>> _enemyInformationMenuObjects = new(new List<(EnemyInformationElement, GameObject)>());
    public ReadOnlyReactiveProperty<List<(EnemyInformationElement, GameObject)>> EnemyInformationMenuObjects => _enemyInformationMenuObjects;

    public ReadOnlyReactiveProperty<bool> IsSelectedInformation {get;}
    public ReadOnlyReactiveProperty<int> ScrollDirection {get;}

    Dictionary<EditMenuType, Dictionary<EditMenuElementType, GameObject>> _editUiComponents = new Dictionary<EditMenuType, Dictionary<EditMenuElementType, GameObject>>();

    List<(T, GameObject)> GetElementObjectPairs<T>(List<T> elements) where T : IEditMenuElement
    {
        List<(T, GameObject)> ans = new List<(T, GameObject)>();
        foreach (T element in elements)
        {
            ans.Add((element, _editUiComponents[element._menuType][element._editMenuElementType]));
        }
        return ans;
    }
}
