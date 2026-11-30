using NSubstitute;
using NUnit.Framework;

// EditSoundTrigger(Edit画面の通知をBGM・SEに変える)を検証する。根拠: ticket-416 実装方針「通知を音に変えるクラス」
[TestFixture]
public class EditSoundTrigger_Test : EditSoundTestFixture
{
    ISoundPlayer _soundPlayer;
    EditSoundTrigger _trigger;

    public override void Setup()
    {
        base.Setup();
        _soundPlayer = Substitute.For<ISoundPlayer>();
        _trigger = new EditSoundTrigger(_editCursorSystem, _editMenuManager, _soundPlayer);
    }

    public override void TearDown()
    {
        _trigger?.Dispose();
        base.TearDown();
    }

    // 構築時にEditのBGMを1回だけ鳴らす
    [Test]
    public void 構築時にEditのBGMを鳴らす()
    {
        _soundPlayer.Received(1).PlayBgm(BgmId.Edit);
        _soundPlayer.Received(1).PlayBgm(Arg.Any<BgmId>());
    }

    // 構築しただけではSEを鳴らさない
    [Test]
    public void 構築しただけではSEを鳴らさない()
    {
        AssertNoSe();
    }

    // 操作してもBGMを鳴らし直さない
    [Test]
    public void 操作してもBGMを鳴らし直さない()
    {
        Tap(_keyboard.enterKey);
        Tap(_keyboard.dKey);

        _soundPlayer.Received(1).PlayBgm(Arg.Any<BgmId>());
    }

    // カーソルが動くと、CursorMoveだけを1回鳴らす
    [Test]
    public void カーソルが動くとCursorMoveを鳴らす()
    {
        GoToHome();
        _soundPlayer.ClearReceivedCalls();

        Tap(_keyboard.sKey);

        AssertOnlySe(SeId.CursorMove);
    }

    // カーソルが動かなければ、何も鳴らさない
    [Test]
    public void カーソルが動かなければ鳴らさない()
    {
        Tap(_keyboard.dKey);

        AssertNoSe();
    }

    // 確定で画面が変わると、Confirmだけを1回鳴らす(カーソル位置が変わってもCursorMoveは鳴らさない)
    [Test]
    public void 確定するとConfirmを鳴らす()
    {
        Tap(_keyboard.enterKey);

        AssertOnlySe(SeId.Confirm);
    }

    // 受け付けられない確定(誰も選ばれていない出撃)では鳴らさない
    [Test]
    public void 受け付けられない確定では鳴らさない()
    {
        GoToHome();
        _soundPlayer.ClearReceivedCalls();

        HomeElementOf(EditMenuElementType.Submit).Confirmed();

        AssertNoSe();
    }

    // EscでBackへカーソルを合わせると、Cancelだけを1回鳴らす(CursorMoveは鳴らさない)
    [Test]
    public void EscでBackへ合わせるとCancelを鳴らす()
    {
        GoToHome();
        _soundPlayer.ClearReceivedCalls();

        Tap(_keyboard.escapeKey);

        AssertOnlySe(SeId.Cancel);
    }

    // Escでスクロールモードを抜けると、Cancelだけを1回鳴らす
    [Test]
    public void Escでスクロールモードを抜けるとCancelを鳴らす()
    {
        GoToHome();
        HomeElementOf(EditMenuElementType.EnemyFrame).Confirmed();
        EnemyInformationOf(EditMenuElementType.EnemyInformation).Confirmed();
        _soundPlayer.ClearReceivedCalls();

        Tap(_keyboard.escapeKey);

        AssertOnlySe(SeId.Cancel);
    }

    // Backの無いミッション選択でEscを押しても鳴らさない
    [Test]
    public void ミッション選択のEscでは鳴らさない()
    {
        Tap(_keyboard.escapeKey);

        AssertNoSe();
    }

    // Dispose後は、カーソル移動・キャンセル・確定のどれでも鳴らさない
    [Test]
    public void Dispose後は鳴らさない()
    {
        GoToHome();
        _soundPlayer.ClearReceivedCalls();

        _trigger.Dispose();
        Tap(_keyboard.sKey);
        Tap(_keyboard.escapeKey);
        Tap(_keyboard.enterKey);

        Assert.AreEqual(EditMenuType.DifficultySelect, _editMenuManager.SetupData.CurrentValue.MenuType, "前提: 操作自体は効いていること");
        Assert.IsEmpty(_soundPlayer.ReceivedCalls());
    }

    void AssertNoSe() => _soundPlayer.DidNotReceive().PlaySe(Arg.Any<SeId>());

    void AssertOnlySe(SeId id)
    {
        _soundPlayer.Received(1).PlaySe(id);
        _soundPlayer.Received(1).PlaySe(Arg.Any<SeId>());
    }
}
