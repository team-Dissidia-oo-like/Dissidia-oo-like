using System;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine.TestTools;

// EditMenuManager.OnConfirmed を検証する。根拠: ticket-416 実装方針「Modelに足す通知」
[TestFixture]
public class EditMenuManager_OnConfirmed_Test : EditSoundTestFixture
{
    // 構築して購読しただけでは流れない
    [Test]
    public void 購読しただけでは流れない()
    {
        Assert.AreEqual(0, CountConfirmed(() => { }));
    }

    // ミッションの確定で1回流れる
    [Test]
    public void ミッションの確定で1回流れる()
    {
        Assert.AreEqual(1, CountConfirmed(GoToDifficultySelect));
    }

    // Enterキーでの確定でも1回だけ流れる
    [Test]
    public void Enterでの確定で1回流れる()
    {
        Assert.AreEqual(1, CountConfirmed(() => Tap(_keyboard.enterKey)));
    }

    // 難易度の確定で1回流れる
    [Test]
    public void 難易度の確定で1回流れる()
    {
        GoToDifficultySelect();

        Assert.AreEqual(1, CountConfirmed(() => _editMenuManager.DifficultySelectElements.CurrentValue.First(e => e._difficulty == Difficulty.Normal).Confirmed()));
    }

    // 難易度選択のBackの確定で1回流れる
    [Test]
    public void 難易度選択のBackの確定で1回流れる()
    {
        GoToDifficultySelect();

        Assert.AreEqual(1, CountConfirmed(() => _editMenuManager.DifficultySelectElements.CurrentValue.First(e => e._editMenuElementType == EditMenuElementType.Back).Confirmed()));
    }

    // Home画面の各要素(Back・自軍枠・敵枠)の確定で1回流れる
    [TestCase(EditMenuElementType.Back)]
    [TestCase(EditMenuElementType.CharacterFrame)]
    [TestCase(EditMenuElementType.EnemyFrame)]
    public void Homeの要素の確定で1回流れる(EditMenuElementType type)
    {
        GoToHome();

        Assert.AreEqual(1, CountConfirmed(() => HomeElementOf(type).Confirmed()));
    }

    // キャラクターの確定で1回流れる
    [Test]
    public void キャラクターの確定で1回流れる()
    {
        GoToHome();
        OpenFrame(1);

        Assert.AreEqual(1, CountConfirmed(() => CharacterElement(_players[0]).Confirmed()));
    }

    // 今開いている枠のキャラクターの確定(割り当ての解除)で1回流れる
    [Test]
    public void 割り当ての解除で1回流れる()
    {
        GoToHome();
        AssignToFrame(1, _players[0]);
        OpenFrame(1);

        Assert.AreEqual(1, CountConfirmed(() => CharacterElement(_players[0]).Confirmed()));
    }

    // キャラクター選択のBackの確定で1回流れる
    [Test]
    public void キャラクター選択のBackの確定で1回流れる()
    {
        GoToHome();
        OpenFrame(1);

        Assert.AreEqual(1, CountConfirmed(() => CharacterSelectBack().Confirmed()));
    }

    // 既に他の枠で選ばれているキャラクターの確定では流れない
    [Test]
    public void 他の枠で選ばれているキャラクターの確定では流れない()
    {
        GoToHome();
        AssignToFrame(1, _players[0]);
        OpenFrame(2);

        Assert.AreEqual(0, CountConfirmed(() => CharacterElement(_players[0]).Confirmed()));
    }

    // 敵情報の確定(スクロールモードに入る)で1回流れる
    [Test]
    public void 敵情報の確定で1回流れる()
    {
        GoToHome();
        HomeElementOf(EditMenuElementType.EnemyFrame).Confirmed();

        Assert.AreEqual(1, CountConfirmed(() => EnemyInformationOf(EditMenuElementType.EnemyInformation).Confirmed()));
    }

    // 敵情報のBackの確定で1回流れる
    [Test]
    public void 敵情報のBackの確定で1回流れる()
    {
        GoToHome();
        HomeElementOf(EditMenuElementType.EnemyFrame).Confirmed();

        Assert.AreEqual(1, CountConfirmed(() => EnemyInformationOf(EditMenuElementType.Back).Confirmed()));
    }

    // 誰も選ばれていない出撃では流れない
    [Test]
    public void 誰も選ばれていない出撃では流れない()
    {
        GoToHome();

        Assert.AreEqual(0, CountConfirmed(() => HomeElementOf(EditMenuElementType.Submit).Confirmed()));
    }

    // 1人でも選ばれていれば、出撃の確定で1回流れる(EditModeではシーン遷移が例外になるため、そのログは無視する)
    [Test]
    public void 出撃の確定で1回流れる()
    {
        GoToHome();
        AssignToFrame(1, _players[0]);
        LogAssert.ignoreFailingMessages = true;
        try
        {
            Assert.AreEqual(1, CountConfirmed(() => HomeElementOf(EditMenuElementType.Submit).Confirmed()));
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    // Escでは流れない(Backへカーソルを合わせるだけで、確定ではない)
    [Test]
    public void Escでは流れない()
    {
        GoToHome();

        Assert.AreEqual(0, CountConfirmed(() => Tap(_keyboard.escapeKey)));
    }

    // カーソル移動では流れない
    [Test]
    public void カーソル移動では流れない()
    {
        GoToHome();

        Assert.AreEqual(0, CountConfirmed(() => Tap(_keyboard.sKey)));
    }

    int CountConfirmed(Action act)
    {
        var count = 0;
        using var subscription = _editMenuManager.OnConfirmed.Subscribe(_ => count++);
        act();
        return count;
    }
}
