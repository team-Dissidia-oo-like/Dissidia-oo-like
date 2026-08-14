using System.Collections.Generic;
using R3;
using UnityEngine;
using System;

public class EditCursorSystem
{
    public EditCursorSystem(EditInput editInput, EditMenuManager editMenuManager)
    {
        _editMenuManager = editMenuManager;

        editInput.MoveValue.Subscribe(moveVector => OnCursorMoved(moveVector));

        editInput.OnFireEvent.Subscribe(_ => Onconfirmed());

        editInput.OnCancelEvent.Subscribe(_ => OnCancel());

        editMenuManager.SetupData.Subscribe(currentMenu =>
        {
            if(currentMenu.MenuType != _currentCursorType.Value)
            {
                _currentCursorType.Value = currentMenu.MenuType;
                OnMenuChanged(currentMenu);
            }

        });

        //スクロールモードを抜けたら、押しっぱなしのキーが残っていてもスクロールを止める
        editMenuManager.IsSelectedInformation.Subscribe(isSelectedInformation =>
        {
            if(!isSelectedInformation) _scrollDirection.Value = 0;
        });
    }
    readonly EditMenuManager _editMenuManager;

    readonly ReactiveProperty<EditMenuType> _currentCursorType = new();
    public ReadOnlyReactiveProperty<EditMenuType> CurrentCursorType => _currentCursorType;

    readonly ReactiveProperty<int> _cursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> CursorIndex => _cursorIndex;

    //EnemyInformationのスクロールモード中に押されている方向。-1:上 / 0:なし / 1:下。pxやdeltaTimeはView側の責務
    readonly ReactiveProperty<int> _scrollDirection = new(0);
    public ReadOnlyReactiveProperty<int> ScrollDirection => _scrollDirection;

    int _maxIndex;
    int _backIndex;
    int SetMaxIndex(int newMaxIndex) => _maxIndex = newMaxIndex;
    void OnCursorMoved(Dictionary<Vector, bool> moveVector)
    {
        //スクロールモード中は上下キーがテキストスクロールに割り当たるため、カーソル移動とは別扱いにする
        if(_currentCursorType.Value == EditMenuType.EnemyInformation && _editMenuManager.IsSelectedInformation.CurrentValue)
        {
            if(moveVector[Vector.Down]) _scrollDirection.Value = 1;
            else if(moveVector[Vector.Up]) _scrollDirection.Value = -1;
            else _scrollDirection.Value = 0;
            return;
        }

        int i = 0;
        switch (_currentCursorType.Value)
        {
            case EditMenuType.MissionSelect:
            case EditMenuType.DifficultySelect:
            case EditMenuType.EnemyInformation:
                if(moveVector[Vector.Right]) i++;
                else if(moveVector[Vector.Left]) i--;

                _cursorIndex.Value = Math.Clamp(_cursorIndex.Value + i, 0, _maxIndex);
            break;

            case EditMenuType.Home:
                if(moveVector[Vector.Up] || moveVector[Vector.Left]) i--;
                else if(moveVector[Vector.Down] || moveVector[Vector.Right]) i++;

                _cursorIndex.Value = Math.Clamp(_cursorIndex.Value + i, 0, _maxIndex);
            break;


        }
    }
    void Onconfirmed()
    {
        IEditMenuElement element = _currentCursorType.Value switch
        {
            EditMenuType.MissionSelect => FindElement(_editMenuManager.MissionSelectElements.CurrentValue),
            EditMenuType.DifficultySelect => FindElement(_editMenuManager.DifficultySelectElements.CurrentValue),
            EditMenuType.Home => FindElement(_editMenuManager.HomeElements.CurrentValue),
            EditMenuType.CharacterSelect => FindElement(_editMenuManager.CharacterSelectElements.CurrentValue),
            EditMenuType.EnemyInformation => FindElement(_editMenuManager.EnemyInformationElements.CurrentValue),
            _ => null
        };

        element?.Confirmed();
    }
    IEditMenuElement FindElement<T>(List<T> elements) where T : IEditMenuElement
    {
        foreach (T element in elements)
        {
            if(element._instanceIndex == _cursorIndex.Value) return element;
        }
        return null;
    }
    void OnCancel()
    {
        //スクロールモード中かどうかの判断とカーソル移動を同じハンドラで行う。
        //別々にSubscribeすると、EditMenuManager側の状態変更が先に走った場合にここで読む値が食い違う
        if(_editMenuManager.IsSelectedInformation.CurrentValue)
        {
            _editMenuManager.ExitScrollMode();
            return;
        }
        if(_backIndex < 0) return;

        _cursorIndex.Value = _backIndex;
    }
    void OnMenuChanged(CursorSetupData cursorSetupData)
    {
        _cursorIndex.Value = cursorSetupData.InitialIndex;
        //遷移前後でInitialIndexの値が偶然同じだとReactivePropertyの通知が飛ばず選択表示が更新されないため、明示的に再通知する
        _cursorIndex.ForceNotify();
        SetMaxIndex(cursorSetupData.MaxIndex);
        _backIndex = cursorSetupData.BackIndex;
    }
}
public readonly struct CursorSetupData
{
    public EditMenuType MenuType { get; }
    public int InitialIndex { get; }
    public int MaxIndex { get; }
    public int BackIndex { get; }

    public CursorSetupData(EditMenuType menuType, int initialIndex, int maxIndex, int backIndex)
    {
        MenuType = menuType;
        InitialIndex = initialIndex;
        MaxIndex = maxIndex;
        BackIndex = backIndex;
    }
}