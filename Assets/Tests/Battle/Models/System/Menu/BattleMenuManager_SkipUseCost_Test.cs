using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// BattleMenuManager が、アビリティ一覧の要素(AbilitySelectElement)に SkipsUseCost(使っても使用回数を消費しないか)を入れることの検証(ticket-385)。
// 根拠: Notionチケット#385「実装方針」
//   - 一覧を作るとき、残り回数を数えているアビリティ(RemainingUses が null でないもの)にだけ、
//     context の WillSelfSkipUseCost() を SkipsUseCost として渡す
//   - 無制限のアビリティや context が null のときは false
// 使用者・対象は実在する生存キャラ。contextは本物の AbilityContext + AbilityUseManager(AbilityUseTestFixture)。
// 使用回数を消費しない状態は、使用者に SkipUseCost=true の NextAbilityBuffDataAsset(大地の魔力)を付けて作る。
public class BattleMenuManager_SkipUseCost_Test
{
    AbilityUseTestFixture _f;
    BattleMenuManager _menu;
    NextAbilityBuffDataAsset _earth;

    [SetUp]
    public void SetUp()
    {
        _f = new AbilityUseTestFixture();
        _menu = new BattleMenuManager();
        _earth = CreateNextAbilityBuff("大地の魔力", skipUseCost: true);
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // ---- 回数制限ありのアビリティ ----

    // 消費しない状態でなければ、回数制限ありの選択肢の SkipsUseCost は false
    [Test]
    public void StartSelection_大地の魔力が無ければ回数制限ありの選択肢はSkipsUseCostがfalse()
    {
        _f.User.Abilities = new List<AbilityDataAsset> { _f.CreateAbility("サンダークレイモア", maxUses: 3) };

        StartSelection();

        Assert.IsFalse(Elements()[0].SkipsUseCost);
    }

    // 使用者に大地の魔力が付いていれば、回数制限ありの選択肢の SkipsUseCost は true
    [Test]
    public void StartSelection_大地の魔力が付いていれば回数制限ありの選択肢はSkipsUseCostがtrue()
    {
        _f.User.Abilities = new List<AbilityDataAsset> { _f.CreateAbility("サンダークレイモア", maxUses: 3) };
        _f.Apply(_f.User, _earth);

        StartSelection();

        Assert.IsTrue(Elements()[0].SkipsUseCost);
    }

    // SkipUseCost=false の次アビリティバフ(倍率だけ)が付いていても、SkipsUseCost は false
    [Test]
    public void StartSelection_SkipUseCostがfalseの次アビリティバフならSkipsUseCostはfalse()
    {
        _f.User.Abilities = new List<AbilityDataAsset> { _f.CreateAbility("サンダークレイモア", maxUses: 3) };
        _f.Apply(_f.User, CreateNextAbilityBuff("倍率だけのバフ", skipUseCost: false));

        StartSelection();

        Assert.IsFalse(Elements()[0].SkipsUseCost);
    }

    // 味方にだけ大地の魔力が付いていても、使用者の選択肢の SkipsUseCost は false
    [Test]
    public void StartSelection_味方にだけ大地の魔力が付いていても使用者の選択肢はSkipsUseCostがfalse()
    {
        _f.User.Abilities = new List<AbilityDataAsset> { _f.CreateAbility("サンダークレイモア", maxUses: 3) };
        _f.Apply(_f.Ally, _earth);

        StartSelection();

        Assert.IsFalse(Elements()[0].SkipsUseCost);
    }

    // 残り0回(RemainingUses=0。nullではない)の選択肢でも、大地の魔力が付いていれば SkipsUseCost は true。使えない(IsUsable=false)ことは変わらない
    [Test]
    public void StartSelection_残り0回の選択肢でも大地の魔力が付いていればSkipsUseCostがtrueで使えないまま()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 1);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.Execute(ability);
        _f.Apply(_f.User, _earth);

        StartSelection();

        Assert.AreEqual(0, Elements()[0].RemainingUses, "事前条件として残り0回であること");
        Assert.IsTrue(Elements()[0].SkipsUseCost);
        Assert.IsFalse(Elements()[0].IsUsable);
    }

    // ---- 無制限のアビリティ ----

    // 無制限(MaxUses=0)の選択肢は、大地の魔力が付いていても SkipsUseCost は false
    [Test]
    public void StartSelection_無制限の選択肢は大地の魔力が付いていてもSkipsUseCostがfalse()
    {
        _f.User.Abilities = new List<AbilityDataAsset> { _f.CreateAbility("メテオ", maxUses: 0) };
        _f.Apply(_f.User, _earth);

        StartSelection();

        Assert.IsNull(Elements()[0].RemainingUses, "事前条件として残り回数を数えていないこと");
        Assert.IsFalse(Elements()[0].SkipsUseCost);
    }

    // 回数制限あり・無制限が混在するとき、大地の魔力が付いていれば回数制限ありの選択肢だけが true になる
    [Test]
    public void StartSelection_混在すると回数制限ありの選択肢だけがSkipsUseCostがtrueになる()
    {
        _f.User.Abilities = new List<AbilityDataAsset>
        {
            _f.CreateAbility("水刃", maxUses: 6),
            _f.CreateAbility("メテオ", maxUses: 0),
            _f.CreateAbility("サンダークレイモア", maxUses: 1),
        };
        _f.Apply(_f.User, _earth);

        StartSelection();

        CollectionAssert.AreEqual(new[] { true, false, true }, Elements().Select(e => e.SkipsUseCost).ToList());
    }

    // ---- 残り回数を数えていないcontext ----

    // context を渡さない(null)とき、回数制限ありの選択肢でも SkipsUseCost は false
    [Test]
    public void StartSelection_contextがnullならSkipsUseCostはfalse()
    {
        _f.User.Abilities = new List<AbilityDataAsset> { _f.CreateAbility("サンダークレイモア", maxUses: 3) };
        _f.Apply(_f.User, _earth);

        _menu.StartSelection(_f.User, _f.Characters);

        Assert.IsFalse(Elements()[0].SkipsUseCost);
    }

    // AbilityUseManager を持たない(残り回数を数えていない)context では、RemainingUses が null なので SkipsUseCost は false
    [Test]
    public void StartSelection_残り回数を数えていないcontextではSkipsUseCostはfalse()
    {
        _f.User.Abilities = new List<AbilityDataAsset> { _f.CreateAbility("サンダークレイモア", maxUses: 3) };
        _f.Apply(_f.User, _earth);
        var context = new AbilityContext(_f.User, _f.Characters, _f.StatusEffectManager, _f.SpecialParameterManager);

        _menu.StartSelection(_f.User, _f.Characters, context);

        Assert.IsNull(Elements()[0].RemainingUses, "事前条件として残り回数を数えていないこと");
        Assert.IsFalse(Elements()[0].SkipsUseCost);
    }

    // ---- 一覧を出した時点で1回だけ判定する ----

    // 一覧を出した後に大地の魔力が解除されても、出ている選択肢の SkipsUseCost は true のまま
    [Test]
    public void StartSelection_一覧を出した後に解除されても選択肢のSkipsUseCostは変わらない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.Apply(_f.User, _earth);
        StartSelection();

        _f.Execute(ability);

        Assert.IsTrue(Elements()[0].SkipsUseCost);
    }

    // 大地の魔力が解除された後に StartSelection をやり直すと、SkipsUseCost は false で数え直される
    [Test]
    public void StartSelection_解除後にやり直すとSkipsUseCostはfalseになる()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.Apply(_f.User, _earth);
        StartSelection();
        _f.Execute(ability);

        StartSelection();

        Assert.IsFalse(Elements()[0].SkipsUseCost);
    }

    // 大地の魔力が付いた後に StartSelection をやり直すと、SkipsUseCost は true で数え直される
    [Test]
    public void StartSelection_付与後にやり直すとSkipsUseCostはtrueになる()
    {
        _f.User.Abilities = new List<AbilityDataAsset> { _f.CreateAbility("サンダークレイモア", maxUses: 3) };
        StartSelection();
        Assert.IsFalse(Elements()[0].SkipsUseCost, "事前条件として付与前はfalseであること");
        _f.Apply(_f.User, _earth);

        StartSelection();

        Assert.IsTrue(Elements()[0].SkipsUseCost);
    }

    void StartSelection() => _menu.StartSelection(_f.User, _f.Characters, _f.Context());

    IReadOnlyList<AbilitySelectElement> Elements() => _menu.AbilitySelectElements.CurrentValue;

    NextAbilityBuffDataAsset CreateNextAbilityBuff(string name, bool skipUseCost)
    {
        var buff = ScriptableObject.CreateInstance<NextAbilityBuffDataAsset>();
        buff.Name = name;
        buff.DurationTurns = 2;
        buff.Frame = EffectFrame.Silver;
        buff.DamageMultiplier = 1.05f;
        buff.SkipUseCost = skipUseCost;
        AbilityUseTestFixture.EnsureStatusEffectId(buff);
        _f.Created.Add(buff);
        return buff;
    }
}
