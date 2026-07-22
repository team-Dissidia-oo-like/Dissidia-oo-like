using UnityEngine;
using R3;
using System.Collections.Generic;

public class EditMenuManager
{
    public EditMenuManager(EditInput editInput, EditCursorSystem editCursorSystem, EnemySetter enemySetter)
    {
        editInput.OnFireEvent.Subscribe(_ => OnConfirmed(_currentCursorIndex));
        editCursorSystem.CursorIndex.Subscribe(index => _currentCursorIndex = index);
        editCursorSystem.CurrentCursorType.Subscribe(type => _cursorType = type);

        //enemySetter.EnemyDataAssets.Subscribe()
    }
    int _currentCursorIndex;
    CursorType _cursorType;
    readonly ReactiveProperty<CursorSetupData> _setupData = new();
    public ReadOnlyReactiveProperty<CursorSetupData> SetupData => _setupData;

    readonly ReactiveProperty<List<HomeMenuElement>> _homeMenuElements = new();
    public ReadOnlyReactiveProperty<List<HomeMenuElement>> HomeMenuElements => _homeMenuElements;
    void OnConfirmed(int currentIndex)
    {
        switch (_cursorType)
        {
            case CursorType.Home:
                _homeMenuElements.Value[currentIndex].Confirmed();
            break;

            case CursorType.CharacterSelect:

            break;

            case CursorType.EnemyInformation:

            break;
        }
    }
}
