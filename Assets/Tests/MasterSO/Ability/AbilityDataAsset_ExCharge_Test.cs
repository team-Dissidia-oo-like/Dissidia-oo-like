using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// AbilityDataAsset.ChargeRequired(チャージの必要量。0=チャージ無し)と、チャージ残量を見る IsUsable(IAbilityContext) の検証。
// 根拠: Spec-Documents main システム/EXチャージ.md「ゲームとしての仕様」「登場クラス」、設計判断/EXチャージ.md D-260・D-263
//   - EXアビリティはチャージが溜まるまで使えない(IsUsable が false。使用条件を満たさないときと同じ)
//   - ChargeRequired が0なら今までどおり常に使える(既存のアセットはそのまま)
//   - すり替わるEX(憑依斬)は、一覧に並ぶ元のアビリティの ChargeRequired と残量で使用可否を決める。すり替わり先は0
// 使用者・対象は実在する生存キャラで、残量は本物の AbilityContext + ExChargeManager 越しに読む。
// 仮定したシグネチャは ExChargeTestFixture・ExChargeBattleFixture の冒頭コメント参照。
public class AbilityDataAsset_ExCharge_Test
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

    // ---- 既定値 ----

    // 新しく作ったアビリティの必要量は0(チャージ無し)。既存のアセットは入れ直さなくても今までどおり動く(D-260)
    [Test]
    public void ChargeRequired_既定は0でチャージ無し()
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        _f.Battle.Created.Add(ability);

        Assert.AreEqual(0, ability.ChargeRequired);
    }

    // ---- チャージ残量と使用可否 ----

    // 戦闘開始時(半分の50)のEXは使えない
    [Test]
    public void IsUsable_開始時の半分のチャージでは使えない()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);

        Assert.IsFalse(_f.IsUsable(ex));
    }

    // 必要量に1足りない(99)ときは使えない(使えるようになる直前の境界)
    [Test]
    public void IsUsable_必要量に1足りなければ使えない()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);
        _f.Act(_f.User, 2);
        _f.Ex.ReceiveDamage(_f.User, 9);
        Assert.AreEqual(99, _f.Charge(ex), "事前条件として99になっていること");

        Assert.IsFalse(_f.IsUsable(ex));
    }

    // 必要量ちょうど(100)溜まれば使える
    [Test]
    public void IsUsable_必要量まで溜まれば使える()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);
        _f.Fill();
        Assert.AreEqual(100, _f.Charge(ex), "事前条件として満タンであること");

        Assert.IsTrue(_f.IsUsable(ex));
    }

    // EXを使って0に戻ると、また使えなくなる
    [Test]
    public void IsUsable_EXを使って0に戻ると使えない()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);
        _f.Fill();
        _f.Manager.NotifyAbilityUsed(_f.User, ex);

        Assert.IsFalse(_f.IsUsable(ex));
    }

    // チャージの要らない(ChargeRequired=0)アビリティは、チャージに関係なく使える
    [Test]
    public void IsUsable_チャージの要らないアビリティは使える()
    {
        var normal = _f.CreateAbility("斬撃", chargeRequired: 0);
        _f.User.Abilities.Add(normal);

        Assert.IsTrue(_f.IsUsable(normal));
    }

    // 使えるかどうかは使用者自身の残量で決まり、別のキャラが満タンでも使用者は使えない
    [Test]
    public void IsUsable_別のキャラが満タンでも使用者は使えない()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities.Add(ex);
        _f.Ally.Abilities.Add(ex);
        _f.Fill(_f.Ally);

        Assert.IsTrue(_f.IsUsable(ex, _f.Ally), "事前条件として満タンのキャラは使えること");
        Assert.IsFalse(_f.IsUsable(ex, _f.User));
    }

    // ---- 使用条件(RequiredBuffs)との組み合わせ ----

    // 満タンでも、必要なバフをまとっていなければ使えない(チャージが使用条件をすり抜けさせない)
    [Test]
    public void IsUsable_満タンでも必要なバフが無ければ使えない()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var ex = _f.CreateAbility("EX-奥義", chargeRequired: 100);
        ex.RequiredBuffs = new[] { buff };
        _f.User.Abilities.Add(ex);
        _f.Fill();

        Assert.IsFalse(_f.IsUsable(ex));
    }

    // 必要なバフをまとっていても、溜まっていなければ使えない
    [Test]
    public void IsUsable_必要なバフをまとっていても溜まっていなければ使えない()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var ex = _f.CreateAbility("EX-奥義", chargeRequired: 100);
        ex.RequiredBuffs = new[] { buff };
        _f.User.Abilities.Add(ex);
        _f.Battle.Apply(_f.User, buff);

        Assert.IsFalse(_f.IsUsable(ex));
    }

    // 必要なバフをまとっていて、満タンなら使える
    [Test]
    public void IsUsable_必要なバフをまとっていて満タンなら使える()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var ex = _f.CreateAbility("EX-奥義", chargeRequired: 100);
        ex.RequiredBuffs = new[] { buff };
        _f.User.Abilities.Add(ex);
        _f.Battle.Apply(_f.User, buff);
        _f.Fill();

        Assert.IsTrue(_f.IsUsable(ex));
    }

    // ---- 派生アビリティ ----

    // IsUsableを上書きしていない派生(BuffConditionalAbilityDataAsset)でも、溜まっていなければ使えない
    [Test]
    public void IsUsable_派生アビリティでも溜まっていなければ使えない()
    {
        var ex = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ex.Name = "EX-薙ぎ払い";
        ex.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>();
        ex.ChargeRequired = 100;
        _f.Battle.Created.Add(ex);
        _f.User.Abilities.Add(ex);

        Assert.IsFalse(_f.IsUsable(ex));
    }

    // 同じ派生アビリティでも、満タンなら使える
    [Test]
    public void IsUsable_派生アビリティでも満タンなら使える()
    {
        var ex = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ex.Name = "EX-薙ぎ払い";
        ex.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>();
        ex.ChargeRequired = 100;
        _f.Battle.Created.Add(ex);
        _f.User.Abilities.Add(ex);
        _f.Fill();

        Assert.IsTrue(_f.IsUsable(ex));
    }

    // ---- すり替わるEX(D-263) ----

    // すり替わり先(ChargeRequired=0)を持てる加護をまとっていても、元のアビリティ(憑依斬)が溜まっていなければ使えない
    [Test]
    public void IsUsable_すり替わるEXは加護をまとっていても元のアビリティが溜まっていなければ使えない()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var variant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);
        var hyoizan = _f.CreateVariantAbility("憑依斬", 100, buff, variant);
        _f.User.Abilities.Add(hyoizan);
        _f.Battle.Apply(_f.User, buff);

        Assert.IsFalse(_f.IsUsable(hyoizan));
    }

    // すり替わるEXは、加護をまとっていて元のアビリティが満タンなら使える
    [Test]
    public void IsUsable_すり替わるEXは加護をまとっていて元のアビリティが満タンなら使える()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var variant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);
        var hyoizan = _f.CreateVariantAbility("憑依斬", 100, buff, variant);
        _f.User.Abilities.Add(hyoizan);
        _f.Battle.Apply(_f.User, buff);
        _f.Fill();

        Assert.IsTrue(_f.IsUsable(hyoizan));
    }

    // すり替わるEXは、元のアビリティが満タンでも、すり替わり先が無い(加護をまとっていない)なら使えない(既存の判定を壊さない)
    [Test]
    public void IsUsable_すり替わるEXは満タンでも加護が無ければ使えない()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var variant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);
        var hyoizan = _f.CreateVariantAbility("憑依斬", 100, buff, variant);
        _f.User.Abilities.Add(hyoizan);
        _f.Fill();

        Assert.IsFalse(_f.IsUsable(hyoizan));
    }

    // すり替わり先はチャージを持たない(ChargeRequired=0)ので、すり替わり先単体の判定はチャージに左右されない
    [Test]
    public void IsUsable_すり替わり先単体はチャージに左右されない()
    {
        var variant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);

        Assert.IsTrue(_f.IsUsable(variant));
    }
}
