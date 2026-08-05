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
        _editUiComponents = editUiManager._editUiComponents;


        // --- EditCursorSystem ---
        editCursorSystem.CurrentCursorType.Subscribe(currentCursorType =>
        {
            
        });

        editCursorSystem.CursorIndex.Subscribe(cursorIndex =>
        {
            
        });

        // --- EditMenuManager ---
        editMenuManager.MissionSelectElements.Subscribe(missionSelectElements => SetMissionMenuObjects(missionSelectElements));

        editMenuManager.DifficultySelectElements.Subscribe(difficultySelectElements => SetDifficultyMenuObjects(difficultySelectElements));

        editMenuManager.HomeElements.Subscribe(homeElements => SetHomeMenuObjects(homeElements));

        editMenuManager.CharacterSelectElements.Subscribe(characterSelectElements => SetCharacterMenuObjects(characterSelectElements));

        editMenuManager.EnemyInformationElements.Subscribe(enemyInformationElements => SetEnemyInformationMenuObjects(enemyInformationElements));

        editMenuManager.IsSelectedInformation.Subscribe(isSelectedInformation =>
        {
            
        });

        
    }
    List<(MissionSelectElement, GameObject)> _missionMenuObjects = new List<(MissionSelectElement, GameObject)>();
    List<(DifficultySelectElement, GameObject)> _difficultySelectMenuObjects = new List<(DifficultySelectElement, GameObject)>();
    List<(HomeElement, GameObject)> _homeMenuObjects = new List<(HomeElement, GameObject)>();
    List<(CharacterSelectElement, GameObject)> _characterSelectMenuObjects = new List<(CharacterSelectElement, GameObject)>();
    List<(EnemyInformationElement, GameObject)> _enemyInformationMenuObjects = new List<(EnemyInformationElement, GameObject)>();
    Dictionary<EditMenuType, Dictionary<EditMenuElementType, GameObject>> _editUiComponents = new Dictionary<EditMenuType, Dictionary<EditMenuElementType, GameObject>>();

    void SetMissionMenuObjects(List<MissionSelectElement> missionSelectElements) => LoopInput(_missionMenuObjects, missionSelectElements);
    
    void SetDifficultyMenuObjects(List<DifficultySelectElement> difficultySelectElements) => LoopInput(_difficultySelectMenuObjects, difficultySelectElements);

    void SetHomeMenuObjects(List<HomeElement> homeElements) => LoopInput(_homeMenuObjects, homeElements);

    void SetCharacterMenuObjects(List<CharacterSelectElement> characterSelectElements) => LoopInput(_characterSelectMenuObjects, characterSelectElements);

    void SetEnemyInformationMenuObjects(List<EnemyInformationElement> enemyInformationElements) => LoopInput(_enemyInformationMenuObjects, enemyInformationElements);








    void LoopInput<T>(List<(T, GameObject)> inputObj, List<T> elements) where T : IEditMenuElement
    {
        foreach (T element in elements)
        {
            inputObj.Add((element, _editUiComponents[element._menuType][element._editMenuElementType]));
        }
    }
}
