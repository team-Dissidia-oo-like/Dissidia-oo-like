using UnityEngine;
using R3;
using System.Collections.Generic;

public class EditMenuManager
{
    public EditMenuManager(EditInput editInput, CursorSystem cursorSystem)
    {
        editInput.OnFireEvent.Subscribe(_ => OnConfirmed(_currentCursorIndex));
        cursorSystem.CursorIndex.Subscribe(index => _currentCursorIndex = index);
    }
    int _currentCursorIndex;
    readonly ReactiveProperty<CursorSetupData> _setupData = new();
    public ReadOnlyReactiveProperty<CursorSetupData> SetupData => _setupData;
    readonly ReactiveProperty<List<EditMenuElement>> _menuElements = new(new List<EditMenuElement>());
    void OnConfirmed(int currentIndex)
    {
        
    }
}

