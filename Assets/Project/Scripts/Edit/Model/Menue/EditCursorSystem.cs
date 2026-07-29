using System.Collections.Generic;
using R3;
using UnityEngine;
using System;

public class EditCursorSystem
{
    public EditCursorSystem(EditInput editInput, EditMenuManager editMenuManager)
    {
        editInput.MoveValue.Subscribe(moveVector => OnCursorMoved(moveVector));

        editInput.OnFireEvent.Subscribe(_ => Onconfirmed());

        editMenuManager.SetupData.Subscribe(currentMenu => 
        {
            if(currentMenu.MenuType != _currentCursorType.Value)
            {
                _currentCursorType.Value = currentMenu.MenuType;
                OnMenuChanged(currentMenu);
            }

        });
    }
    readonly ReactiveProperty<MenuType> _currentCursorType = new();
    public ReadOnlyReactiveProperty<MenuType> CurrentCursorType => _currentCursorType;

    readonly ReactiveProperty<int> _cursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> CursorIndex => _cursorIndex;

    int _maxIndex;
    int SetMaxIndex(int newMaxIndex) => _maxIndex = newMaxIndex;
    void OnCursorMoved(Dictionary<Vector, bool> moveVector)
    {
        int i = 0;
        switch (_currentCursorType.Value)
        {
            case MenuType.MissionSelect:
                if(moveVector[Vector.Right]) i++;
                else if(moveVector[Vector.Left]) i--;

                _cursorIndex.Value = Math.Clamp(_cursorIndex.Value + i, 0, _maxIndex);
            break;

            case MenuType.Home:
                if(moveVector[Vector.Up] || moveVector[Vector.Left]) i--;
                else if(moveVector[Vector.Down] || moveVector[Vector.Right]) i++;

                _cursorIndex.Value = Math.Clamp(_cursorIndex.Value + i, 0, _maxIndex);
            break;


        }
    }
    void Onconfirmed()
    {
        
    }
    void OnMenuChanged(CursorSetupData cursorSetupData)
    {
        _cursorIndex.Value = cursorSetupData.InitialIndex;
        SetMaxIndex(cursorSetupData.MaxIndex);    
    }
}
public readonly struct CursorSetupData
{
    public MenuType MenuType { get; }
    public int InitialIndex { get; }
    public int MaxIndex { get; }

    public CursorSetupData(MenuType menuType, int initialIndex, int maxIndex)
    {
        MenuType = menuType;
        InitialIndex = initialIndex;
        MaxIndex = maxIndex;
    }
}