using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

[TestFixture]
public class EditInput_Test : InputTestFixture
{
    private Gamepad _gamepad;
    private Keyboard _keyboard;
    private EditInput _editInput;

    public override void Setup()
    {
        base.Setup();

        // 仮想デバイスの追加（PlayerInputActionsのバインディングに合わせて追加）
        _gamepad = InputSystem.AddDevice<Gamepad>();
        _keyboard = InputSystem.AddDevice<Keyboard>();

        // テスト対象のインスタンス生成
        _editInput = new EditInput();
    }

    public override void TearDown()
    {
        _editInput?.Dispose();
        base.TearDown();
    }

    [Test]
    public void Move_RightInput_UpdatesMoveValueCorrectly()
    {
        Press(_keyboard.dKey);

        // Assert: MoveValue の判定結果を検証
        var values = _editInput.MoveValue.CurrentValue;
        Assert.IsTrue(values[Vector.Right], "Right should be true");
        Assert.IsFalse(values[Vector.Left], "Left should be false");
        Assert.IsFalse(values[Vector.Up], "Up should be false");
        Assert.IsFalse(values[Vector.Down], "Down should be false");
    }

    [Test]
    public void Move_UpLeftInput_UpdatesMoveValueCorrectly()
    {
        // Act: スティックを左上(X=-1.0, Y=1.0)に傾ける
        Set(_gamepad.leftStick, new Vector2(-1.0f, 1.0f));

        // Assert
        var values = _editInput.MoveValue.CurrentValue;
        Assert.IsTrue(values[Vector.Left], "Left should be true");
        Assert.IsTrue(values[Vector.Up], "Up should be true");
        Assert.IsFalse(values[Vector.Right], "Right should be false");
        Assert.IsFalse(values[Vector.Down], "Down should be false");
    }

    [Test]
    public void Move_ReleaseInput_ResetsAllToFalse()
    {
        // Arrange: 一度右に入力した状態にする
        Set(_gamepad.leftStick, new Vector2(1.0f, 0.0f));

        // Act: 入力をニュートラルに戻す
        Set(_gamepad.leftStick, Vector2.zero);

        // Assert: すべて false に戻っていることを検証
        var values = _editInput.MoveValue.CurrentValue;
        Assert.IsFalse(values[Vector.Right]);
        Assert.IsFalse(values[Vector.Left]);
        Assert.IsFalse(values[Vector.Up]);
        Assert.IsFalse(values[Vector.Down]);
    }

    [Test]
    public void Fire_ButtonPressed_EmitsOnFireEvent()
    {
        // Arrange: R3 イベントが発火したかを保持するフラグ
        bool isFired = false;
        using var disposable = _editInput.OnFireEvent.Subscribe(_ => isFired = true);

        // Act: ゲームパッドの South ボタン（A/×ボタン等）を押す
        Press(_keyboard.enterKey);

        // Assert: イベントが発火したかを検証
        Assert.IsTrue(isFired, "OnFireEvent should be emitted when button is pressed.");
    }

    [Test]
    public void Cancel_ButtonPressed_EmitsOnCancelEvent()
    {
        // Arrange: R3 イベントが発火したかを保持するフラグ
        bool isCanceled = false;
        using var disposable = _editInput.OnCancelEvent.Subscribe(_ => isCanceled = true);

        // Act: Escapeキーを押す
        Press(_keyboard.escapeKey);

        // Assert: イベントが発火したかを検証
        Assert.IsTrue(isCanceled, "OnCancelEvent should be emitted when button is pressed.");
    }
}