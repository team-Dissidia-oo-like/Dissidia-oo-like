using NUnit.Framework;
using R3;

// EditCursorSystem.OnCursorMoved / OnCanceled を検証する。根拠: ticket-416 実装方針「Modelに足す通知」
[TestFixture]
public class EditCursorSystem_SoundNotification_Test : EditSoundTestFixture
{
    int _moved;
    int _canceled;
    CompositeDisposable _subscriptions;

    public override void Setup()
    {
        base.Setup();
        _moved = 0;
        _canceled = 0;
        _subscriptions = new CompositeDisposable();
        _editCursorSystem.OnCursorMoved.Subscribe(_ => _moved++).AddTo(_subscriptions);
        _editCursorSystem.OnCanceled.Subscribe(_ => _canceled++).AddTo(_subscriptions);
    }

    public override void TearDown()
    {
        _subscriptions?.Dispose();
        base.TearDown();
    }

    // 難易度選択で右へ動くと、OnCursorMovedがキーを離すまでを通じて1回だけ流れる
    [Test]
    public void 難易度選択_右に動くとOnCursorMovedが1回流れる()
    {
        GoToDifficultySelect();

        Tap(_keyboard.dKey);

        Assert.AreEqual(1, _moved);
    }

    // 難易度選択の右端で右を押しても、OnCursorMovedは流れない
    [Test]
    public void 難易度選択_右端ではOnCursorMovedが流れない()
    {
        GoToDifficultySelect();
        Tap(_keyboard.dKey);
        _moved = 0;

        Tap(_keyboard.dKey);

        Assert.AreEqual(0, _moved);
    }

    // 難易度選択の左端(Back)で左を押しても、OnCursorMovedは流れない
    [Test]
    public void 難易度選択_左端ではOnCursorMovedが流れない()
    {
        GoToDifficultySelect();
        Tap(_keyboard.aKey);
        Assert.AreEqual(0, _editCursorSystem.CursorIndex.CurrentValue, "前提: 左端にいること");
        _moved = 0;

        Tap(_keyboard.aKey);

        Assert.AreEqual(0, _moved);
    }

    // 難易度選択で、カーソルの動かない上下を押してもOnCursorMovedは流れない
    [Test]
    public void 難易度選択_上下ではOnCursorMovedが流れない()
    {
        GoToDifficultySelect();

        Tap(_keyboard.wKey);
        Tap(_keyboard.sKey);

        Assert.AreEqual(0, _moved);
    }

    // ミッションが1件だけのミッション選択では、左右を押してもOnCursorMovedは流れない
    [Test]
    public void ミッション選択_1件だけならOnCursorMovedが流れない()
    {
        Tap(_keyboard.dKey);
        Tap(_keyboard.aKey);

        Assert.AreEqual(0, _moved);
    }

    // Home画面で動くたびにOnCursorMovedが1回ずつ流れる
    [Test]
    public void Home_動くたびにOnCursorMovedが1回ずつ流れる()
    {
        GoToHome();

        Tap(_keyboard.sKey);
        Tap(_keyboard.dKey);
        Tap(_keyboard.wKey);

        Assert.AreEqual(3, _moved);
    }

    // Home画面の先頭(Back)で上を押しても、OnCursorMovedは流れない
    [Test]
    public void Home_先頭ではOnCursorMovedが流れない()
    {
        GoToHome();
        Tap(_keyboard.wKey);
        Assert.AreEqual(0, _editCursorSystem.CursorIndex.CurrentValue, "前提: 先頭にいること");
        _moved = 0;

        Tap(_keyboard.wKey);

        Assert.AreEqual(0, _moved);
    }

    // キャラクター選択で隣のマスへ動くと、OnCursorMovedが1回流れる
    [Test]
    public void キャラクター選択_右に動くとOnCursorMovedが1回流れる()
    {
        GoToHome();
        OpenFrame(1);

        Tap(_keyboard.dKey);

        Assert.AreEqual(1, _moved);
    }

    // キャラクター選択で先頭のマスからBackへ動いたときも、OnCursorMovedが1回流れる
    [Test]
    public void キャラクター選択_左でBackへ動くとOnCursorMovedが1回流れる()
    {
        GoToHome();
        OpenFrame(1);

        Tap(_keyboard.aKey);

        Assert.AreEqual(0, _editCursorSystem.CursorIndex.CurrentValue, "前提: Backへ動いていること");
        Assert.AreEqual(1, _moved);
    }

    // キャラクター選択の上端で上を押しても、OnCursorMovedは流れない
    [Test]
    public void キャラクター選択_上端ではOnCursorMovedが流れない()
    {
        GoToHome();
        OpenFrame(1);

        Tap(_keyboard.wKey);

        Assert.AreEqual(0, _moved);
    }

    // キャラクター選択で、行き先のマスにキャラクターがいないときはOnCursorMovedが流れない(4体なので2行目は1列目だけ)
    [Test]
    public void キャラクター選択_行き先が無いとOnCursorMovedが流れない()
    {
        GoToHome();
        OpenFrame(1);
        Tap(_keyboard.dKey);
        _moved = 0;

        Tap(_keyboard.sKey);

        Assert.AreEqual(0, _moved);
    }

    // 敵情報のスクロールモード中の上下はスクロールなので、OnCursorMovedは流れない
    [Test]
    public void スクロールモード中の上下ではOnCursorMovedが流れない()
    {
        EnterScrollMode();

        Tap(_keyboard.sKey);
        Tap(_keyboard.wKey);

        Assert.AreEqual(0, _moved);
    }

    // 確定で次の画面へ進んでカーソルが初期位置に変わっても、OnCursorMovedは流れない
    [Test]
    public void 確定で画面が変わってもOnCursorMovedは流れない()
    {
        Assert.AreEqual(0, _editCursorSystem.CursorIndex.CurrentValue, "前提: 次の画面の初期位置(1)と違うこと");

        Tap(_keyboard.enterKey);

        Assert.AreEqual(1, _editCursorSystem.CursorIndex.CurrentValue, "前提: 画面が変わりカーソルが動いていること");
        Assert.AreEqual(0, _moved);
    }

    // Backの確定で前の画面の位置へカーソルが戻っても、OnCursorMovedは流れない
    [Test]
    public void Backの確定で前の画面に戻ってもOnCursorMovedは流れない()
    {
        GoToHome();
        OpenFrame(3);
        Tap(_keyboard.escapeKey);

        Tap(_keyboard.enterKey);

        Assert.AreEqual(3, _editCursorSystem.CursorIndex.CurrentValue, "前提: 開いた枠の位置へ戻っていること");
        Assert.AreEqual(0, _moved);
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

    // EscでBackへカーソルを合わせたとき、カーソル位置は変わるがOnCursorMovedは流れない
    [Test]
    public void EscでBackへ合わせてもOnCursorMovedは流れない()
    {
        GoToHome();

        Tap(_keyboard.escapeKey);

        Assert.AreEqual(0, _moved);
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

    // Escでスクロールモードを抜けたとき、OnCursorMovedは流れない
    [Test]
    public void Escでスクロールモードを抜けてもOnCursorMovedは流れない()
    {
        EnterScrollMode();

        Tap(_keyboard.escapeKey);

        Assert.AreEqual(0, _moved);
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
