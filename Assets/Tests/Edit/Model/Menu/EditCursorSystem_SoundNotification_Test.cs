using NUnit.Framework;
using R3;

// EditCursorSystem.OnCanceled を検証する。根拠: ticket-416 実装方針「Modelに足す通知」
[TestFixture]
public class EditCursorSystem_SoundNotification_Test : EditSoundTestFixture
{
    int _canceled;
    CompositeDisposable _subscriptions;

    public override void Setup()
    {
        base.Setup();
        _canceled = 0;
        _subscriptions = new CompositeDisposable();
        _editCursorSystem.OnCanceled.Subscribe(_ => _canceled++).AddTo(_subscriptions);
    }

    public override void TearDown()
    {
        _subscriptions?.Dispose();
        base.TearDown();
    }

    // EscでBackへカーソルを合わせると、OnCanceledが1回流れる(各画面で同じ)
    [TestCase(EditMenuType.DifficultySelect)]
    [TestCase(EditMenuType.Home)]
    [TestCase(EditMenuType.CharacterSelect)]
    [TestCase(EditMenuType.EnemyInformation)]
    public void EscでBackへ合わせるとOnCanceledが1回流れる(EditMenuType menuType)
    {
        GoTo(menuType);

        Tap(_keyboard.escapeKey);

        Assert.AreEqual(0, _editCursorSystem.CursorIndex.CurrentValue, "前提: Backに合っていること");
        Assert.AreEqual(1, _canceled);
    }

    // Escでスクロールモードを抜けると、OnCanceledが1回流れる
    [Test]
    public void Escでスクロールモードを抜けるとOnCanceledが1回流れる()
    {
        EnterScrollMode();

        Tap(_keyboard.escapeKey);

        Assert.IsFalse(_editMenuManager.IsSelectedInformation.CurrentValue, "前提: スクロールモードを抜けていること");
        Assert.AreEqual(1, _canceled);
    }

    // Backの無いミッション選択でEscを押しても、OnCanceledは流れない
    [Test]
    public void ミッション選択のEscではOnCanceledが流れない()
    {
        Tap(_keyboard.escapeKey);

        Assert.AreEqual(0, _canceled);
    }

    // カーソル移動と確定では、OnCanceledは流れない(Backの確定も含む)
    [Test]
    public void カーソル移動と確定ではOnCanceledが流れない()
    {
        GoToDifficultySelect();

        Tap(_keyboard.aKey);
        Tap(_keyboard.enterKey);

        Assert.AreEqual(EditMenuType.MissionSelect, _editMenuManager.SetupData.CurrentValue.MenuType, "前提: Backが確定されたこと");
        Assert.AreEqual(0, _canceled);
    }

    void GoTo(EditMenuType menuType)
    {
        if (menuType == EditMenuType.DifficultySelect)
        {
            GoToDifficultySelect();
            return;
        }
        GoToHome();
        if (menuType == EditMenuType.CharacterSelect) OpenFrame(1);
        if (menuType == EditMenuType.EnemyInformation) HomeElementOf(EditMenuElementType.EnemyFrame).Confirmed();
    }

    void EnterScrollMode()
    {
        GoTo(EditMenuType.EnemyInformation);
        EnemyInformationOf(EditMenuElementType.EnemyInformation).Confirmed();
    }
}
