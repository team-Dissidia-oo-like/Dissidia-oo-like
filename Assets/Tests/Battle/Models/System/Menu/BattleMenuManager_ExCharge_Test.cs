using System.Collections.Generic;
using NUnit.Framework;
using R3;

// BattleMenuManager が、アビリティ一覧の要素(AbilitySelectElement)にチャージの割合(ChargeRatio)を入れ、
// 溜まっていないEXを確定させないことの検証。
// 根拠: Spec-Documents main システム/EXチャージ.md「ゲームとしての仕様」「表示」「登場クラス」、設計判断/EXチャージ.md D-263
//   - 一覧を作るときにチャージの割合(ChargeRatio。チャージ無しならnull)を要素に入れる
//   - 表示する値は一覧が出た時点の1回だけ読む(使用可否と同じ)。一覧を開いている間に増えることは無い
//   - 溜まっていなければ一覧でグレーになり確定できない(使用条件を満たさないときと同じ。D-146)
//   - すり替わるEXは、一覧に並ぶ元のアビリティ(憑依斬)で1つのチャージを数える
// 使用者・対象は実在する生存キャラ。contextは本物の AbilityContext + AbilityUseManager + ExChargeManager。
// 仮定: AbilitySelectElement.ChargeRatio は float?(割合 = 残量 / 必要量。0〜1)。
//   その他の仮定したシグネチャは ExChargeTestFixture・ExChargeBattleFixture の冒頭コメント参照。
public class BattleMenuManager_ExCharge_Test
{
    const float Tolerance = 1e-5f;

    ExChargeBattleFixture _f;
    BattleMenuManager _menu;

    [SetUp]
    public void SetUp()
    {
        _f = new ExChargeBattleFixture();
        _menu = new BattleMenuManager();
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // ---- 選択肢が持つチャージの割合 ----

    // 戦闘開始時(50/100)のEXの選択肢は、割合0.5を持つ
    [Test]
    public void StartSelection_開始時のEXの選択肢は割合0_5を持つ()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };

        StartSelection();

        Assert.IsNotNull(Elements()[0].ChargeRatio);
        Assert.AreEqual(0.5f, Elements()[0].ChargeRatio.Value, Tolerance);
    }

    // 溜まった量に応じた割合(70/100で0.7)を持つ
    [Test]
    public void StartSelection_溜まった量に応じた割合を持つ()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        _f.Act(_f.User, 1);

        StartSelection();

        Assert.AreEqual(0.7f, Elements()[0].ChargeRatio.Value, Tolerance);
    }

    // 割合は必要量に対する比で、必要量が200のEXは開始時100、+20で120になり120/200=0.6を持つ
    [Test]
    public void StartSelection_割合は必要量に対する比になる()
    {
        var ex = _f.CreateAbility("EX-大技", chargeRequired: 200);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        _f.Act(_f.User, 1);

        StartSelection();

        Assert.AreEqual(0.6f, Elements()[0].ChargeRatio.Value, Tolerance);
    }

    // 満タンのEXの選択肢は割合1を持ち、使える
    [Test]
    public void StartSelection_満タンのEXの選択肢は割合1で使える()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        _f.Fill();

        StartSelection();

        Assert.AreEqual(1f, Elements()[0].ChargeRatio.Value, Tolerance);
        Assert.IsTrue(Elements()[0].IsUsable);
    }

    // EXを使って0に戻った後の選択肢は、割合0を持つ(nullではない)
    [Test]
    public void StartSelection_0に戻ったEXの選択肢は割合0を持つ()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        _f.Fill();
        _f.Manager.NotifyAbilityUsed(_f.User, ex);

        StartSelection();

        Assert.IsNotNull(Elements()[0].ChargeRatio);
        Assert.AreEqual(0f, Elements()[0].ChargeRatio.Value, Tolerance);
    }

    // チャージの要らないアビリティの選択肢は、割合を持たない(null。ゲージを出さない)
    [Test]
    public void StartSelection_チャージの要らない選択肢は割合を持たない()
    {
        var normal = _f.CreateAbility("斬撃", chargeRequired: 0);
        _f.User.Abilities = new List<AbilityDataAsset> { normal };

        StartSelection();

        Assert.IsNull(Elements()[0].ChargeRatio);
    }

    // EXとEX以外が混在するとき、選択肢ごとにそれぞれの割合が設定される(全部同じ値で埋められていない)
    [Test]
    public void StartSelection_混在すると選択肢ごとに割合が設定される()
    {
        var normal = _f.CreateAbility("斬撃", chargeRequired: 0);
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        var ex200 = _f.CreateAbility("EX-大技", chargeRequired: 200);
        _f.User.Abilities = new List<AbilityDataAsset> { normal, ex, ex200 };
        _f.Act(_f.User, 1);

        StartSelection();

        Assert.IsNull(Elements()[0].ChargeRatio);
        Assert.AreEqual(0.7f, Elements()[1].ChargeRatio.Value, Tolerance);
        Assert.AreEqual(0.6f, Elements()[2].ChargeRatio.Value, Tolerance);
    }

    // 割合は使用者自身の残量で決まり、別のキャラが満タンでも使用者の割合は変わらない
    [Test]
    public void StartSelection_割合は使用者自身の残量で決まる()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        _f.Ally.Abilities = new List<AbilityDataAsset> { ex };
        _f.Fill(_f.Ally);

        StartSelection();

        Assert.AreEqual(0.5f, Elements()[0].ChargeRatio.Value, Tolerance);
    }

    // ---- 一覧が出た時点の1回だけ読む ----

    // 一覧を出した後に溜まっても、選択肢の割合と使用可否は変わらない
    [Test]
    public void StartSelection_一覧を出した後に溜まっても割合は変わらない()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        StartSelection();

        _f.Fill();

        Assert.AreEqual(0.5f, Elements()[0].ChargeRatio.Value, Tolerance);
        Assert.IsFalse(Elements()[0].IsUsable);
    }

    // StartSelectionをやり直すと、そのときの残量で読み直される
    [Test]
    public void StartSelection_やり直すと新しい残量で読み直される()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        StartSelection();
        _f.Fill();

        StartSelection();

        Assert.AreEqual(1f, Elements()[0].ChargeRatio.Value, Tolerance);
        Assert.IsTrue(Elements()[0].IsUsable);
    }

    // ---- 溜まっていないEX ----

    // 溜まっていないEXは一覧から消えず、IsUsable=falseで残る(グレー表示の元)
    [Test]
    public void StartSelection_溜まっていないEXは一覧に残り使えない選択肢になる()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };

        StartSelection();

        Assert.AreEqual(1, Elements().Count);
        Assert.AreSame(ex, Elements()[0].Ability);
        Assert.IsFalse(Elements()[0].IsUsable);
    }

    // 溜まっていないEXの選択肢でConfirmしても、OnSelectionConfirmedは発火しない
    [Test]
    public void Confirm_溜まっていないEXではOnSelectionConfirmedが発火しない()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        StartSelection();
        var fired = false;
        using var subscription = _menu.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _menu.Confirm(0, 0);

        Assert.IsFalse(fired);
    }

    // 満タンのEXの選択肢は確定できる
    [Test]
    public void Confirm_満タンのEXは確定できる()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        _f.Fill();
        StartSelection();
        BattleAbilitySelection? confirmed = null;
        using var subscription = _menu.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _menu.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(ex, confirmed.Value.Ability);
    }

    // メニューで確定しただけではチャージは0に戻らない(戻すのは技の実行直後のBattleLoop。D-262)
    [Test]
    public void Confirm_確定しただけではチャージは減らない()
    {
        var ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _f.User.Abilities = new List<AbilityDataAsset> { ex };
        _f.Fill();
        StartSelection();

        _menu.Confirm(0, 0);

        Assert.AreEqual(100, _f.Charge(ex));
    }

    // ---- すり替わるEX(D-263) ----

    // すり替わるEX(憑依斬)は、すり替わり先(ChargeRequired=0)ではなく元のアビリティの残量で割合を持つ
    [Test]
    public void StartSelection_すり替わるEXは元のアビリティの割合を持つ()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var variant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);
        var hyoizan = _f.CreateVariantAbility("憑依斬", 100, buff, variant);
        _f.User.Abilities = new List<AbilityDataAsset> { hyoizan };
        _f.Battle.Apply(_f.User, buff);
        _f.Act(_f.User, 1);

        StartSelection();

        Assert.AreSame(variant, Elements()[0].ResolvedAbility, "事前条件としてすり替わっていること");
        Assert.IsNotNull(Elements()[0].ChargeRatio);
        Assert.AreEqual(0.7f, Elements()[0].ChargeRatio.Value, Tolerance);
    }

    // すり替わるEXは、加護をまとっていても元のアビリティが溜まっていなければ使えない選択肢になる
    [Test]
    public void StartSelection_すり替わるEXは溜まっていなければ使えない()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var variant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);
        var hyoizan = _f.CreateVariantAbility("憑依斬", 100, buff, variant);
        _f.User.Abilities = new List<AbilityDataAsset> { hyoizan };
        _f.Battle.Apply(_f.User, buff);

        StartSelection();

        Assert.IsFalse(Elements()[0].IsUsable);
    }

    // すり替わるEXは、加護をまとっていて元のアビリティが満タンなら、割合1で使える選択肢になる
    [Test]
    public void StartSelection_すり替わるEXは満タンなら割合1で使える()
    {
        var buff = _f.Battle.CreateBuff("青龍の加護");
        var variant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);
        var hyoizan = _f.CreateVariantAbility("憑依斬", 100, buff, variant);
        _f.User.Abilities = new List<AbilityDataAsset> { hyoizan };
        _f.Battle.Apply(_f.User, buff);
        _f.Fill();

        StartSelection();

        Assert.AreEqual(1f, Elements()[0].ChargeRatio.Value, Tolerance);
        Assert.IsTrue(Elements()[0].IsUsable);
    }

    // すり替わり先が変わっても(青龍→濡烏)、元のアビリティの1つのチャージを共有し、同じ割合を持つ
    [Test]
    public void StartSelection_すり替わり先が変わっても同じチャージの割合を持つ()
    {
        var seiryu = _f.Battle.CreateBuff("青龍の加護");
        var nureba = _f.Battle.CreateBuff("濡烏の加護");
        var seiryuVariant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);
        var nurebaVariant = _f.CreateAbility("憑依斬(濡鳥)", chargeRequired: 0);
        var hyoizan = _f.CreateVariantAbility("憑依斬", 100, seiryu, seiryuVariant);
        hyoizan.Variants.Add(new BuffVariantAbilityDataAsset.Variant { RequiredBuff = nureba, Ability = nurebaVariant });
        _f.User.Abilities = new List<AbilityDataAsset> { hyoizan };
        _f.Battle.Apply(_f.User, nureba);
        _f.Act(_f.User, 1);

        StartSelection();

        Assert.AreSame(nurebaVariant, Elements()[0].ResolvedAbility, "事前条件として濡烏側にすり替わっていること");
        Assert.AreEqual(0.7f, Elements()[0].ChargeRatio.Value, Tolerance);
    }

    void StartSelection() => _menu.StartSelection(_f.User, _f.Battle.Characters, _f.Context());

    IReadOnlyList<AbilitySelectElement> Elements() => _menu.AbilitySelectElements.CurrentValue;
}
