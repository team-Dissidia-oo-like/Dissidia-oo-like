using System.Collections.Generic;
using R3;
using UnityEngine;
using System;

public class EditCursorSystem
{
    public EditCursorSystem(EditInput editInput, EditMenuManager editMenuManager)
    {
        _editMenuManager = editMenuManager;

        editInput.MoveValue.Subscribe(moveVector => MoveCursor(moveVector));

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

    // 入力でカーソル位置が実際に変わったときだけ流す。画面遷移や一覧の更新での位置のリセットでは流さない
    readonly Subject<Unit> _onCursorMoved = new();
    public Observable<Unit> OnCursorMoved => _onCursorMoved;

    // Cancel入力で、スクロールモードを抜けたとき・Backへカーソルを合わせたとき流す
    readonly Subject<Unit> _onCanceled = new();
    public Observable<Unit> OnCanceled => _onCanceled;

    int _maxIndex;
    int _backIndex = -1; // Backの位置。Backの無い画面では-1(最初のミッション選択は種類が初期値と同じでOnMenuChangedを通らないため、初期値も-1にする)
    int SetMaxIndex(int newMaxIndex) => _maxIndex = newMaxIndex;
    void MoveCursor(Dictionary<Vector, bool> moveVector)
    {
        //スクロールモード中は上下キーがテキストスクロールに割り当たるため、カーソル移動とは別扱いにする
        if(_currentCursorType.Value == EditMenuType.EnemyInformation && _editMenuManager.IsSelectedInformation.CurrentValue)
        {
            if(moveVector[Vector.Down]) _scrollDirection.Value = 1;
            else if(moveVector[Vector.Up]) _scrollDirection.Value = -1;
            else _scrollDirection.Value = 0;
            return;
        }

        int previousIndex = _cursorIndex.Value;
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

            case EditMenuType.CharacterSelect:
                _cursorIndex.Value = MoveCharacterSelectCursor(_cursorIndex.Value, moveVector);
            break;
        }

        if(_cursorIndex.Value != previousIndex) _onCursorMoved.OnNext(Unit.Default);
    }

    //Back(0)を左端の外側とみなし、残りをCharacterSelectColumns列のグリッドとして左右=列移動・上下=行移動を行う
    const int CharacterSelectColumns = 3;
    int MoveCharacterSelectCursor(int current, Dictionary<Vector, bool> moveVector)
    {
        if(current == 0)
        {
            return moveVector[Vector.Right] && _maxIndex >= 1 ? 1 : current;
        }

        int zeroBased = current - 1;
        int row = zeroBased / CharacterSelectColumns;
        int col = zeroBased % CharacterSelectColumns;

        if(moveVector[Vector.Left])
        {
            if(row == 0 && col == 0) return 0;//先頭行の列0から左でBackへ
            if(col == 0) return current;//他の行の列0は左に行き場が無い
            col--;
        }
        else if(moveVector[Vector.Right]) col++;
        else if(moveVector[Vector.Up]) row--;
        else if(moveVector[Vector.Down]) row++;
        else return current;

        if(row < 0 || col < 0 || col >= CharacterSelectColumns) return current;//グリッド範囲外へは動かさない

        int next = row * CharacterSelectColumns + col + 1;
        return next <= _maxIndex ? next : current;//そのマスに要素が無ければ動かさない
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
            _onCanceled.OnNext(Unit.Default);
            return;
        }
        if(_backIndex < 0) return;

        _cursorIndex.Value = _backIndex;
        _onCanceled.OnNext(Unit.Default);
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