using System.Collections.Generic;
using R3;
using UnityEngine;

public class EditUiManager
{
    public EditUiManager(EditUiDatabase editUiDatabase)
    {
        if(editUiDatabase.IsLoadedEditUis.CurrentValue) 
        {
            _editUiComponents = new Dictionary<EditMenuType, Dictionary<EditMenuElementType, List<GameObject>>>
        {
            {EditMenuType.MissionSelect, new Dictionary<EditMenuElementType, List<GameObject>>()},
            {EditMenuType.DifficultySelect, new Dictionary<EditMenuElementType, List<GameObject>>()},
            {EditMenuType.Home, new Dictionary<EditMenuElementType, List<GameObject>>()},
            {EditMenuType.CharacterSelect, new Dictionary<EditMenuElementType, List<GameObject>>()},
            {EditMenuType.EnemyInformation, new Dictionary<EditMenuElementType, List<GameObject>>()}
        };

        _editUiComponents[EditMenuType.MissionSelect].Add(EditMenuElementType.MissionFrame, new List<GameObject>(editUiDatabase.EditUiObjects[EditMenuType.MissionSelect]));

        _editUiComponents[EditMenuType.DifficultySelect].Add(EditMenuElementType.Back, new List<GameObject>{editUiDatabase.BackObject});
        _editUiComponents[EditMenuType.DifficultySelect].Add(EditMenuElementType.MissionDifficulty, new List<GameObject>(editUiDatabase.EditUiObjects[EditMenuType.DifficultySelect]));

        _editUiComponents[EditMenuType.Home].Add(EditMenuElementType.Back, new List<GameObject>{editUiDatabase.BackObject});
        _editUiComponents[EditMenuType.Home].Add(
            EditMenuElementType.CharacterFrame, new List<GameObject>(editUiDatabase.EditUiObjects[EditMenuType.Home].FindAll(obj => obj.CompareTag("CharacterFrameObject"))));
        _editUiComponents[EditMenuType.Home].Add(
            EditMenuElementType.EnemyFrame, new List<GameObject>(editUiDatabase.EditUiObjects[EditMenuType.Home].FindAll(obj => obj.CompareTag("EnemyFrameObject"))));
        _editUiComponents[EditMenuType.Home].Add(
            EditMenuElementType.Submit, new List<GameObject>{editUiDatabase.SubmitObject});

        _editUiComponents[EditMenuType.CharacterSelect].Add(EditMenuElementType.Back, new List<GameObject>{editUiDatabase.BackObject});
        _editUiComponents[EditMenuType.CharacterSelect].Add(EditMenuElementType.Character, new List<GameObject>(editUiDatabase.EditUiObjects[EditMenuType.CharacterSelect]));

        _editUiComponents[EditMenuType.EnemyInformation].Add(EditMenuElementType.Back, new List<GameObject>{editUiDatabase.BackObject});
        _editUiComponents[EditMenuType.EnemyInformation].Add(EditMenuElementType.EnemyInformation, new List<GameObject>(editUiDatabase.EditUiObjects[EditMenuType.EnemyInformation]));
        }
        else Debug.LogError("EditDatabaseがロードされていません");
    }
    public Dictionary<EditMenuType, Dictionary<EditMenuElementType, List<GameObject>>> _editUiComponents {get; private set;}

}
