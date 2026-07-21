using UnityEngine.InputSystem;
using UnityEngine;
using System;
using R3;
using System.Collections.Generic;

public class EditInput
{
    PlayerInputActions _inputActions;
    readonly ReactiveProperty<Dictionary<Vector, bool>> _moveValue = new();
    public ReadOnlyReactiveProperty<Dictionary<Vector, bool>> MoveValue => _moveValue;
    private readonly Subject<Unit> _onFire = new();
    public Observable<Unit> OnFireEvent => _onFire;
    private readonly CompositeDisposable _disposables = new();

    public EditInput()
    {
        // インスタンス化
        _inputActions = new PlayerInputActions();

        // コールバックの登録
        // Move (Vector2)
        _inputActions.Edit.Move.performed += OnMove;
        _inputActions.Edit.Move.canceled += OnMove;

        // Fire (Button)
        _inputActions.Edit.Fire.performed += OnFire;

        // 入力の有効化（これを行わないと入力を検知しません）
        _inputActions.Enable();

        _moveValue.AddTo(_disposables);
        _onFire.AddTo(_disposables);
    }

    private void OnMove(InputAction.CallbackContext context)
    {
        // 入力されたVector2の値を保持する
        var axis = context.ReadValue<Vector2>();
        if(axis.x > 0) _moveValue.Value[Vector.Right] = true;
        else if(axis.x < 0) _moveValue.Value[Vector.Left] = true;
        else if(axis.x == 0)
        {
            _moveValue.Value[Vector.Right] = false;
            _moveValue.Value[Vector.Left] = false;
        }
        
        if(axis.y > 0) _moveValue.Value[Vector.Up] = true;
        else if(axis.y < 0) _moveValue.Value[Vector.Down] = true;
        else if(axis.y == 0)
        {
            _moveValue.Value[Vector.Up] = false;
            _moveValue.Value[Vector.Down] = false;
        }
    }

    private void OnFire(InputAction.CallbackContext context)
    {
        // Fireが押されたことをイベントとして発行する
        _onFire.OnNext(Unit.Default);
    }

    // Modelが破棄される際のクリーンアップ処理
    public void Dispose()
    {
        if (_inputActions != null)
        {
            _inputActions.Disable();
            _inputActions.Edit.Move.performed -= OnMove;
            _inputActions.Edit.Move.canceled -= OnMove;
            _inputActions.Edit.Fire.performed -= OnFire;
            _inputActions.Dispose();
        }
    }
}
public enum Vector
{
    Up,
    Down,
    Left,
    Right
}
