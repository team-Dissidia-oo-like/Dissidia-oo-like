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
    private readonly Subject<int> _onPauseMove = new();
    public Observable<int> OnPauseMoveEvent => _onPauseMove;
    private readonly Subject<Unit> _onPauseConfirm = new();
    public Observable<Unit> OnPauseConfirmEvent => _onPauseConfirm;
    private readonly Subject<Unit> _onPauseCancel = new();
    public Observable<Unit> OnPauseCancelEvent => _onPauseCancel;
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

        // ポーズメニュー操作 (Pause ActionMap、ポーズ中のみ有効化する)
        _inputActions.Pause.Move.performed += OnPauseMove;
        _inputActions.Pause.Confirm.performed += OnPauseConfirm;
        _inputActions.Pause.Cancel.performed += OnPauseCancel;

        // 入力の有効化（これを行わないと入力を検知しません）
        _inputActions.Enable();
        // Pause ActionMapは一時停止中のみ有効化するため、初期状態では無効化しておく
        _inputActions.Pause.Disable();

        _moveValue.AddTo(_disposables);
        _onFire.AddTo(_disposables);
        _onCancel.AddTo(_disposables);
        _onEnemyTargetShortcut.AddTo(_disposables);
        _onPauseMove.AddTo(_disposables);
        _onPauseConfirm.AddTo(_disposables);
        _onPauseCancel.AddTo(_disposables);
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

    private void OnPauseMove(InputAction.CallbackContext context)
    {
        // 上下いずれかの入力を-1(上)/+1(下)として発行する(左右は無視する)
        var axis = context.ReadValue<Vector2>();
        if (axis.y > 0) _onPauseMove.OnNext(-1);
        else if (axis.y < 0) _onPauseMove.OnNext(1);
    }

    private void OnPauseConfirm(InputAction.CallbackContext context)
    {
        // ポーズメニューの確定入力が押されたことをイベントとして発行する
        _onPauseConfirm.OnNext(Unit.Default);
    }

    private void OnPauseCancel(InputAction.CallbackContext context)
    {
        // ポーズメニューのキャンセル入力が押されたことをイベントとして発行する
        _onPauseCancel.OnNext(Unit.Default);
    }

    // BattleActionMap/PauseActionMapを排他的に切り替える(BattlePauseState.Pause/Resumeから呼ばれる)
    public void SetPaused(bool isPaused)
    {
        if (isPaused)
        {
            _inputActions.Battle.Disable();
            _inputActions.Pause.Enable();
        }
        else
        {
            _inputActions.Pause.Disable();
            _inputActions.Battle.Enable();
        }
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
            _inputActions.Pause.Move.performed -= OnPauseMove;
            _inputActions.Pause.Confirm.performed -= OnPauseConfirm;
            _inputActions.Pause.Cancel.performed -= OnPauseCancel;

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
