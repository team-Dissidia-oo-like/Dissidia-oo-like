using NUnit.Framework;

// ExChargeManager が、溜まり方の共通の数値を定数ではなく ExChargeSettingsDataAsset から読むことの検証。
// 根拠: Spec-Documents main システム/EXチャージ.md「概要」(増え方の共通の数値は ExChargeSettingsDataAsset が持つ)・
//   「登場クラス」(行動の量・被ダメージの係数・上限・下限・開始時の割合)、設計判断/EXチャージ.md「ゲートで落とした候補」
// 仕様の値(20・1・30・5・50%)と区別できる値を入れ、その値どおりに増えることを確かめる。
// 仮定したフィールド名は ExChargeTestFixture の冒頭コメント参照。
public class ExChargeManager_Settings_Test
{
    ExChargeTestFixture _f;

    [TearDown]
    public void TearDown()
    {
        _f?.Dispose();
    }

    (CharacterStatus user, AbilityDataAsset ex, AbilityDataAsset normal) Setup()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        var normal = _f.CreateAbility("斬撃", chargeRequired: 0);
        var user = _f.CreateCharacter("player", 100, CharacterTeam.Player, normal, ex);
        return (user, ex, normal);
    }

    // 開始時の割合を30%にすると、必要量100のEXは30から始まる
    [Test]
    public void GetCharge_開始時の割合は設定から読む()
    {
        _f = new ExChargeTestFixture(initialChargeRatio: 0.3f);
        var (user, ex, _) = Setup();

        Assert.AreEqual(30, _f.Charge(user, ex));
    }

    // 開始時の割合を0にすると、0から始まる
    [Test]
    public void GetCharge_開始時の割合が0なら0から始まる()
    {
        _f = new ExChargeTestFixture(initialChargeRatio: 0f);
        var (user, ex, _) = Setup();

        Assert.AreEqual(0, _f.Charge(user, ex));
    }

    // 行動の量を15にすると、EX以外を1回使うと+15される
    [Test]
    public void NotifyAbilityUsed_行動の量は設定から読む()
    {
        _f = new ExChargeTestFixture(actionCharge: 15);
        var (user, ex, normal) = Setup();

        _f.Manager.NotifyAbilityUsed(user, normal);

        Assert.AreEqual(65, _f.Charge(user, ex));
    }

    // 被ダメージの係数を2にすると、最大HPの10%で+20される
    [Test]
    public void OnMotionFinished_被ダメージの係数は設定から読む()
    {
        _f = new ExChargeTestFixture(damageChargePerHpPercent: 2);
        var (user, ex, _) = Setup();

        _f.ReceiveDamage(user, 10);

        Assert.AreEqual(70, _f.Charge(user, ex));
    }

    // 1回の上限を20にすると、最大HPの25%でも+20で切られる
    [Test]
    public void OnMotionFinished_上限は設定から読む()
    {
        _f = new ExChargeTestFixture(maxDamageCharge: 20);
        var (user, ex, _) = Setup();

        _f.ReceiveDamage(user, 25);

        Assert.AreEqual(70, _f.Charge(user, ex));
    }

    // 下限を10%にすると、最大HPの9%では溜まらない
    [Test]
    public void OnMotionFinished_下限は設定から読み未満なら溜まらない()
    {
        _f = new ExChargeTestFixture(minDamageHpPercent: 10);
        var (user, ex, _) = Setup();

        _f.ReceiveDamage(user, 9);

        Assert.AreEqual(50, _f.Charge(user, ex));
    }

    // 下限を10%にすると、最大HPの10%ちょうどなら溜まる(+10)
    [Test]
    public void OnMotionFinished_下限は設定から読みちょうどなら溜まる()
    {
        _f = new ExChargeTestFixture(minDamageHpPercent: 10);
        var (user, ex, _) = Setup();

        _f.ReceiveDamage(user, 10);

        Assert.AreEqual(60, _f.Charge(user, ex));
    }
}
