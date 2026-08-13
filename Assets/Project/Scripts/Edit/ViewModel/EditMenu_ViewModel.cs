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

        // --- EditUiManager ---
        editUiManager.IsLoadedUiComponents.Subscribe(_ => _editUiComponents = editUiManager._editUiComponents);

        // --- EditCursorSystem ---
        MenuType = editCursorSystem.CurrentCursorType.ToReadOnlyReactiveProperty();
        CurorIndex = editCursorSystem.CursorIndex.ToReadOnlyReactiveProperty();

        // --- EditMenuManager ---
        MissionMenuObjects = editMenuManager.MissionSelectElements.Select(missionSelectElements => GetElementObjectPairs(missionSelectElements)).ToReadOnlyReactiveProperty();

        DifficultySelectMenuObjects = editMenuManager.DifficultySelectElements.Select(difficultySelectElements => GetElementObjectPairs(difficultySelectElements)).ToReadOnlyReactiveProperty();

        HomeMenuObjects = editMenuManager.HomeElements.Select(homeElements => GetElementObjectPairs(homeElements)).ToReadOnlyReactiveProperty();

        CharacterSelectMenuObjects = editMenuManager.CharacterSelectElements.Select(characterSelectElements => GetElementObjectPairs(characterSelectElements)).ToReadOnlyReactiveProperty();

        EnemyInformationMenuObjects = editMenuManager.EnemyInformationElements.Select(enemyInformationElements => GetElementObjectPairs(enemyInformationElements)).ToReadOnlyReactiveProperty();

        IsSelectedInformation = editMenuManager.IsSelectedInformation.ToReadOnlyReactiveProperty();

        ScrollDirection = editCursorSystem.ScrollDirection.ToReadOnlyReactiveProperty();

    }
    
    public ReadOnlyReactiveProperty<EditMenuType> MenuType {get;}
    public ReadOnlyReactiveProperty<int> CurorIndex {get;}

    public ReadOnlyReactiveProperty<List<(MissionSelectElement, GameObject)>> MissionMenuObjects {get;}
    public ReadOnlyReactiveProperty<List<(DifficultySelectElement, GameObject)>> DifficultySelectMenuObjects {get;}
    public ReadOnlyReactiveProperty<List<(HomeElement, GameObject)>> HomeMenuObjects {get;}
    public ReadOnlyReactiveProperty<List<(CharacterSelectElement, GameObject)>> CharacterSelectMenuObjects {get;}
    public ReadOnlyReactiveProperty<List<(EnemyInformationElement, GameObject)>> EnemyInformationMenuObjects {get;}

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
