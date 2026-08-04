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
        // --- Private ---
        if(editUiDatabase.IsLoadedEditUis.CurrentValue) _editTemplates = editUiDatabase.EditTemplateUis;
        else Debug.LogError("EditUiDatabaseのロードが完了していません");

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

        
    }
    Dictionary<EditMenuType, List<GameObject>> _editTemplates = new Dictionary<EditMenuType, List<GameObject>>();
}
