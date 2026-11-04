using NUnit.Framework;

// AbilityContext(IAbilityContext)が、使用者のチャージ残量を IsUsable・メニューへ渡す窓口になることの検証。
// 根拠: Spec-Documents main システム/EXチャージ.md「登場クラス」(IAbilityContext/AbilityContext: 使用者のチャージ残量を IsUsable・メニューへ渡す窓口)
// 窓口は ExChargeManager の値をそのまま使用者のIDで引くだけなので、使用者の切り替え・EXかどうか・増減の反映を確かめる。
// 仮定したシグネチャは ExChargeTestFixture・ExChargeBattleFixture の冒頭コメント参照。
public class AbilityContext_ExCharge_Test
{
    ExChargeBattleFixture _f;

    [SetUp]
    public void SetUp()
    {
        _f = new ExChargeBattleFixture();
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // 使用者のEXの残量を返す(開始時は半分の50)
    [Test]
    public void GetSelfCharge_使用者のEXの残量を返す()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);

        Assert.AreEqual(50, _f.Context().GetSelfCharge(ex));
    }

    // 増えた後の残量を返す(ExChargeManagerの値を読む)
    [Test]
    public void GetSelfCharge_増えた後の残量を返す()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);
        _f.Act(_f.User, 1);

        Assert.AreEqual(70, _f.Context().GetSelfCharge(ex));
    }

    // 使用者(Self)の残量を返し、別のキャラの残量は返さない
    [Test]
    public void GetSelfCharge_別のキャラではなく使用者の残量を返す()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);
        _f.Ally.Abilities.Add(ex);
        _f.Fill(_f.Ally);

        Assert.AreEqual(50, _f.Context(_f.User).GetSelfCharge(ex));
        Assert.AreEqual(100, _f.Context(_f.Ally).GetSelfCharge(ex));
    }

    // チャージの要らないアビリティは残量を持たない(null)
    [Test]
    public void GetSelfCharge_チャージの要らないアビリティはnull()
    {
        var normal = _f.CreateAbility("斬撃", chargeRequired: 0);
        _f.User.Abilities.Add(normal);

        Assert.IsNull(_f.Context().GetSelfCharge(normal));
    }

    // IAbilityContext越し(インターフェースの型)でも同じ残量が読める
    [Test]
    public void GetSelfCharge_IAbilityContext越しでも読める()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);
        IAbilityContext context = _f.Context();

        Assert.AreEqual(50, context.GetSelfCharge(ex));
    }
}
