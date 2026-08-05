using System.Collections.Generic;
using R3;
using UnityEngine;

public class EditUiManager
{
    public EditUiManager(EditUiDatabase editUiDatabase)
    {
        if(editUiDatabase.IsLoadedEditUis.CurrentValue) 
        {
            _editUiComponents = new Dictionary<EditMenuType, Dictionary<EditMenuElementType, GameObject>>
            {
                {EditMenuType.MissionSelect, new Dictionary<EditMenuElementType, GameObject>
                {
                    {EditMenuElementType.MissionFrame, editUiDatabase.EditUiObjects[EditMenuElementType.MissionFrame]}
                }
                    },

                {EditMenuType.DifficultySelect, new Dictionary<EditMenuElementType, GameObject>
                {
                    {EditMenuElementType.Back, editUiDatabase.EditUiObjects[EditMenuElementType.Back]},
                    {EditMenuElementType.MissionDifficulty, editUiDatabase.EditUiObjects[EditMenuElementType.MissionDifficulty]}
                }
                    },

                {EditMenuType.Home, new Dictionary<EditMenuElementType, GameObject>
                {
                    {EditMenuElementType.Back, editUiDatabase.EditUiObjects[EditMenuElementType.Back]},
                    {EditMenuElementType.CharacterFrame, editUiDatabase.EditUiObjects[EditMenuElementType.CharacterFrame]},
                    {EditMenuElementType.EnemyFrame, editUiDatabase.EditUiObjects[EditMenuElementType.EnemyFrame]},
                    {EditMenuElementType.Submit, editUiDatabase.EditUiObjects[EditMenuElementType.Submit]}
                }
                    },
                
                {EditMenuType.CharacterSelect, new Dictionary<EditMenuElementType, GameObject>
                {
                    {EditMenuElementType.Back, editUiDatabase.EditUiObjects[EditMenuElementType.Back]},
                    {EditMenuElementType.Character, editUiDatabase.EditUiObjects[EditMenuElementType.Character]}
                }
                    },
                {EditMenuType.EnemyInformation, new Dictionary<EditMenuElementType, GameObject>
                {
                    {EditMenuElementType.Back, editUiDatabase.EditUiObjects[EditMenuElementType.Back]},
                    {EditMenuElementType.EnemyInformation, editUiDatabase.EditUiObjects[EditMenuElementType.EnemyInformation]}
                }
                }
            };
            _isLoadedUiComponents.OnNext(true);
        }
        else Debug.LogError("EditDatabaseがロードされていません");
    }
    readonly Subject<bool> _isLoadedUiComponents = new();
    public Observable<bool> IsLoadedUiComponents => _isLoadedUiComponents;
    public Dictionary<EditMenuType, Dictionary<EditMenuElementType, GameObject>> _editUiComponents {get; private set;}

}
