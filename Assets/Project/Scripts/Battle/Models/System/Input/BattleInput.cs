using UnityEngine.InputSystem;
using UnityEngine;
using R3;
using System;
using System.Collections.Generic;

public class BattleInput : IDisposable
{
    PlayerInputActions _inputActions;
    readonly ReactiveProperty<Dictionary<Vector, bool>> _moveValue = new(new Dictionary<Vector, bool>
    {
        {Vector.Up, false},
        {Vector.Down, false},
        {Vector.Left, false},
        {Vector.Right, false}
    });
    public ReadOnlyReactiveProperty<Dictionary<Vector, bool>> MoveValue => _moveValue;
    private readonly Subject<Unit> _onFire = new();
    public Observable<Unit> OnFireEvent => _onFire;
    private readonly Subject<Unit> _onCancel = new();
    public Observable<Unit> OnCancelEvent => _onCancel;
    private readonly Subject<int> _onEnemyTargetShortcut = new();
    public Observable<int> OnEnemyTargetShortcutEvent => _onEnemyTargetShortcut;
    private readonly CompositeDisposable _disposables = new();

    public BattleInput()
    {
        // インスタンス化
        _inputActions = new PlayerInputActions();

        // コールバックの登録
        // Move (Vector2)
        _inputActions.Battle.Move.performed += OnMove;
        _inputActions.Battle.Move.canceled += OnMove;

        // Fire (Button)
        _inputActions.Battle.Fire.performed += OnFire;

        // Cancel (Button)
        _inputActions.Battle.Cancel.performed += OnCancel;

        // 敵ターゲットカーソルショートカット (Button)
        _inputActions.Battle.EnemyTargetPrev.performed += OnEnemyTargetPrev;
        _inputActions.Battle.EnemyTargetNext.performed += OnEnemyTargetNext;

        // 入力の有効化（これを行わないと入力を検知しません）
        _inputActions.Enable();

        _moveValue.AddTo(_disposables);
        _onFire.AddTo(_disposables);
        _onCancel.AddTo(_disposables);
        _onEnemyTargetShortcut.AddTo(_disposables);
    }

    private void OnMove(InputAction.CallbackContext context)
    {
        var axis = context.ReadValue<Vector2>();
        var dict = _moveValue.Value;

        dict[Vector.Right] = axis.x > 0;
        dict[Vector.Left]  = axis.x < 0;
        dict[Vector.Up]    = axis.y > 0;
        dict[Vector.Down]  = axis.y < 0;

        // 辞書の中身を書き換えたことを R3 に通知する
        _moveValue.ForceNotify();
    }

    private void OnFire(InputAction.CallbackContext context)
    {
        // Fireが押されたことをイベントとして発行する
        _onFire.OnNext(Unit.Default);
    }

    private void OnCancel(InputAction.CallbackContext context)
    {
        // Cancelが押されたことをイベントとして発行する
        _onCancel.OnNext(Unit.Default);
    }

    private void OnEnemyTargetPrev(InputAction.CallbackContext context)
    {
        // Qキーが押されたことを-1として発行する
        _onEnemyTargetShortcut.OnNext(-1);
    }

    private void OnEnemyTargetNext(InputAction.CallbackContext context)
    {
        // Eキーが押されたことを+1として発行する
        _onEnemyTargetShortcut.OnNext(1);
    }

    // Modelが破棄される際のクリーンアップ処理
    public void Dispose()
    {
        if (_inputActions != null)
        {
            _inputActions.Disable();
            _inputActions.Battle.Move.performed -= OnMove;
            _inputActions.Battle.Move.canceled -= OnMove;
            _inputActions.Battle.Fire.performed -= OnFire;
            _inputActions.Battle.Cancel.performed -= OnCancel;
            _inputActions.Battle.EnemyTargetPrev.performed -= OnEnemyTargetPrev;
            _inputActions.Battle.EnemyTargetNext.performed -= OnEnemyTargetNext;

            // Edit Mode テスト等で Destroy が呼ばれるのを防ぐため、
            // Application.isPlaying の状態で破棄方法を変えるか、Disposeの呼び出しを安全にする
            if (Application.isPlaying)
            {
                _inputActions.Dispose();
            }
            else
            {
                // Edit Mode 時は UnityEditor の安全な破棄ルールに任せるか、
                // 参照を切るだけで十分な場合が多いです
                _inputActions = null;
            }
        }

        _disposables.Dispose();
    }
}
