using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

[TestFixture]
public class BattleInput_Test : InputTestFixture
{
    private Gamepad _gamepad;
    private Keyboard _keyboard;
    private BattleInput _battleInput;

    public override void Setup()
    {
        base.Setup();

        // 仮想デバイスの追加（PlayerInputActionsのバインディングに合わせて追加）
        _gamepad = InputSystem.AddDevice<Gamepad>();
        _keyboard = InputSystem.AddDevice<Keyboard>();

        // テスト対象のインスタンス生成
        _battleInput = new BattleInput();
    }

    public override void TearDown()
    {
        _battleInput?.Dispose();
        base.TearDown();
    }

    // BattleInput内部が保持する PlayerInputActions を、リフレクションで取り出すヘルパー。
    // Battle/Edit マップのバインディングは同一（WASD/Enter/Escape）のため、
    // 単純な入力→反応の確認だけでは「実装が誤って Edit マップを購読していても」テストが通ってしまう。
    // それを検出するため、Edit マップだけを無効化した上で反応するかを確認する。
    private static PlayerInputActions GetInnerInputActions(BattleInput battleInput)
    {
        var field = typeof(BattleInput).GetField("_inputActions", BindingFlags.NonPublic | BindingFlags.Instance);
        return (PlayerInputActions)field.GetValue(battleInput);
    }

    // Dキー押下でMoveValueのRightのみtrueになる
    [Test]
    public void Move_RightInput_UpdatesMoveValueCorrectly()
    {
        Press(_keyboard.dKey);

        // Assert: MoveValue の判定結果を検証
        var values = _battleInput.MoveValue.CurrentValue;
        Assert.IsTrue(values[Vector.Right], "Right should be true");
        Assert.IsFalse(values[Vector.Left], "Left should be false");
        Assert.IsFalse(values[Vector.Up], "Up should be false");
        Assert.IsFalse(values[Vector.Down], "Down should be false");
    }

    // A+W同時押下でMoveValueのLeft/Upが同時にtrueになる
    [Test]
    public void Move_UpLeftInput_UpdatesMoveValueCorrectly()
    {
        Press(_keyboard.aKey);
        Press(_keyboard.wKey);

        // Assert
        var values = _battleInput.MoveValue.CurrentValue;
        Assert.IsTrue(values[Vector.Left], "Left should be true");
        Assert.IsTrue(values[Vector.Up], "Up should be true");
        Assert.IsFalse(values[Vector.Right], "Right should be false");
        Assert.IsFalse(values[Vector.Down], "Down should be false");
    }

    // スティック入力を中立に戻すとMoveValueが全方向falseに戻る
    [Test]
    public void Move_ReleaseInput_ResetsAllToFalse()
    {
        // Arrange: 一度右に入力した状態にする
        Set(_gamepad.leftStick, new Vector2(1.0f, 0.0f));

        // Act: 入力をニュートラルに戻す
        Set(_gamepad.leftStick, Vector2.zero);

        // Assert: すべて false に戻っていることを検証
        var values = _battleInput.MoveValue.CurrentValue;
        Assert.IsFalse(values[Vector.Right]);
        Assert.IsFalse(values[Vector.Left]);
        Assert.IsFalse(values[Vector.Up]);
        Assert.IsFalse(values[Vector.Down]);
    }

    // Enterキー押下でOnFireEventが発火する
    [Test]
    public void Fire_ButtonPressed_EmitsOnFireEvent()
    {
        // Arrange: R3 イベントが発火したかを保持するフラグ
        bool isFired = false;
        using var disposable = _battleInput.OnFireEvent.Subscribe(_ => isFired = true);

        // Act: Enterキーを押す
        Press(_keyboard.enterKey);

        // Assert: イベントが発火したかを検証
        Assert.IsTrue(isFired, "OnFireEvent should be emitted when button is pressed.");
    }

    // Escapeキー押下でOnCancelEventが発火する
    [Test]
    public void Cancel_ButtonPressed_EmitsOnCancelEvent()
    {
        // Arrange: R3 イベントが発火したかを保持するフラグ
        bool isCanceled = false;
        using var disposable = _battleInput.OnCancelEvent.Subscribe(_ => isCanceled = true);

        // Act: Escapeキーを押す
        Press(_keyboard.escapeKey);

        // Assert: イベントが発火したかを検証
        Assert.IsTrue(isCanceled, "OnCancelEvent should be emitted when button is pressed.");
    }

    // EditマップをDisableしてもBattleマップ側の購読なのでMove入力に反応する(誤配線検出用)
    [Test]
    public void Move_EditMapDisabled_StillUpdatesMoveValue()
    {
        // Arrange: 同一アセット内の Edit マップだけを無効化する（Battle マップは有効のまま）
        var inputActions = GetInnerInputActions(_battleInput);
        inputActions.Edit.Disable();

        // Act
        Press(_keyboard.dKey);

        // Assert: Battle マップに正しく購読していれば、Edit マップが無効でも反応する
        var values = _battleInput.MoveValue.CurrentValue;
        Assert.IsTrue(values[Vector.Right], "Right should be true even when the Edit map is disabled, proving Move is wired to the Battle map.");
    }

    // EditマップをDisableしてもBattleマップ側の購読なのでOnFireEventが発火する(誤配線検出用)
    [Test]
    public void Fire_EditMapDisabled_StillEmitsOnFireEvent()
    {
        // Arrange: 同一アセット内の Edit マップだけを無効化する（Battle マップは有効のまま）
        var inputActions = GetInnerInputActions(_battleInput);
        inputActions.Edit.Disable();
        bool isFired = false;
        using var disposable = _battleInput.OnFireEvent.Subscribe(_ => isFired = true);

        // Act
        Press(_keyboard.enterKey);

        // Assert: Battle マップに正しく購読していれば、Edit マップが無効でも発火する
        Assert.IsTrue(isFired, "OnFireEvent should be emitted even when the Edit map is disabled, proving Fire is wired to the Battle map.");
    }

    // EditマップをDisableしてもBattleマップ側の購読なのでOnCancelEventが発火する(誤配線検出用)
    [Test]
    public void Cancel_EditMapDisabled_StillEmitsOnCancelEvent()
    {
        // Arrange: 同一アセット内の Edit マップだけを無効化する（Battle マップは有効のまま）
        var inputActions = GetInnerInputActions(_battleInput);
        inputActions.Edit.Disable();
        bool isCanceled = false;
        using var disposable = _battleInput.OnCancelEvent.Subscribe(_ => isCanceled = true);

        // Act
        Press(_keyboard.escapeKey);

        // Assert: Battle マップに正しく購読していれば、Edit マップが無効でも発火する
        Assert.IsTrue(isCanceled, "OnCancelEvent should be emitted even when the Edit map is disabled, proving Cancel is wired to the Battle map.");
    }
}
