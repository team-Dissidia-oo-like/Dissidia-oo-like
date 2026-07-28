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
    readonly ReactiveProperty<CursorType> _currentCursorType = new();
    public ReadOnlyReactiveProperty<CursorType> CurrentCursorType => _currentCursorType;

    readonly ReactiveProperty<int> _cursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> CursorIndex => _cursorIndex;

    int _maxIndex;
    int SetMaxIndex(int newMaxIndex) => _maxIndex = newMaxIndex;
    void OnCursorMoved(Dictionary<Vector, bool> moveVector)
    {
        int i = 0;
        switch (_currentCursorType.Value)
        {
            case CursorType.MissionSelect:
                if(moveVector[Vector.Right]) i++;
                else if(moveVector[Vector.Left]) i--;

                _cursorIndex.Value = Math.Clamp(_cursorIndex.Value + i, 0, _maxIndex);
            break;

            case CursorType.Home:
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
public enum CursorType
{
    MissionSelect,
    DifficultySelect,
    Home,
    CharacterSelect,
    EnemyInformation
}
public readonly struct CursorSetupData
{
    public CursorType MenuType { get; }
    public int InitialIndex { get; }
    public int MaxIndex { get; }

    public CursorSetupData(CursorType menuType, int initialIndex, int maxIndex)
    {
        MenuType = menuType;
        InitialIndex = initialIndex;
        MaxIndex = maxIndex;
    }
}