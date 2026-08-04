using System;
using System.Collections.Generic;
using UnityEngine;

public class EditMenu_ViewModel
{
    public EditMenu_ViewModel(
        EditUiDatabase editUiDatabase,
        EditMenuManager editMenuManager,
        EditCursorSystem editCursorSystem
    )
    {
        // --- EditCursorSystem ---
        editCursorSystem.CurrentCursorType.Subscribe(currentCursorType =>
        {
            currentCursorType
        });

        editCursorSystem.CursorIndex.Subscribe(cursorIndex =>
        {
            
        });

        // --- EditMenuManager ---
        editMenuManager.MissionSelectElements.Subscribe(missionSelectElements =>
        {
            
        });

        editMenuManager.DifficultySelectElements.Subscribe(difficultySelectElements =>
        {
            
        });

        editMenuManager.HomeElements.Subscribe(homeElements =>
        {
            
        });

        editMenuManager.CharacterSelectElements.Subscribe(characterSelectElements =>
        {
            
        });

        editMenuManager.EnemyInformationElements.Subscribe(enemyInformationElements =>
        {
            
        });

        editMenuManager.IsSelectedInformation.Subscribe(isSelectedInformation =>
        {
            
        });

        // --- Private ---
        foreach (EditMenuType editMenuType in (EditMenuType[])Enum.GetValues(typeof(EditMenuType)))
        {
            _menuObjects.Add(editMenuType, )
        }

    }
    Dictionary<EditMenuType, List<GameObject>> _menuObjects = new Dictionary<EditMenuType, List<GameObject>>();
}
