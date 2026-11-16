using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// IAbilityContext/AbilityContext.WillSelfSkipUseCost が、使用者が次に使うアビリティで使用回数を消費しないかを返すことの検証(ticket-385)。
// 根拠: Notionチケット#385「実装方針」
//   - IAbilityContext に bool WillSelfSkipUseCost() を足す(既定実装は false)
//   - AbilityContext では、使用者に付いている効果のうち最初の NextAbilityBuffDataAsset の SkipUseCost を返す
//     (AbilityExecutor が実際に消費を飛ばすか判定するのと同じ見方)。付いていなければ false
// 使用者・対象は実在する生存キャラ。contextは本物の AbilityContext + AbilityUseManager(AbilityUseTestFixture)。
public class AbilityContext_SkipUseCost_Test
{
    AbilityUseTestFixture _f;

    [SetUp]
    public void SetUp()
    {
        _f = new AbilityUseTestFixture();
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // ---- 既定実装 ----

    // IAbilityContext の既定実装(WillSelfSkipUseCostを実装しない文脈)では false を返す
    [Test]
    public void WillSelfSkipUseCost_IAbilityContextの既定実装はfalse()
    {
        IAbilityContext context = new DefaultOnlyContext();

        Assert.IsFalse(context.WillSelfSkipUseCost());
    }

    // ---- 効果の有無 ----

    // 使用者に何も効果が付いていなければ false
    [Test]
    public void WillSelfSkipUseCost_効果が何も付いていなければfalse()
    {
        Assert.IsFalse(_f.Context().WillSelfSkipUseCost());
    }

    // 使用者に SkipUseCost=true の NextAbilityBuffDataAsset(大地の魔力)が付いていれば true
    [Test]
    public void WillSelfSkipUseCost_SkipUseCostがtrueの次アビリティバフが付いていればtrue()
    {
        _f.Apply(_f.User, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));

        Assert.IsTrue(_f.Context().WillSelfSkipUseCost());
    }

    // 使用者に SkipUseCost=false の NextAbilityBuffDataAsset(倍率だけのバフ)が付いていても false
    [Test]
    public void WillSelfSkipUseCost_SkipUseCostがfalseの次アビリティバフならfalse()
    {
        _f.Apply(_f.User, CreateNextAbilityBuff("倍率だけのバフ", skipUseCost: false));

        Assert.IsFalse(_f.Context().WillSelfSkipUseCost());
    }

    // NextAbilityBuffDataAsset ではない普通のバフだけが付いていても false
    [Test]
    public void WillSelfSkipUseCost_普通のバフだけならfalse()
    {
        _f.Apply(_f.User, _f.CreateBuff("加速"));

        Assert.IsFalse(_f.Context().WillSelfSkipUseCost());
    }

    // 普通のバフが先に付いていても、その後ろの SkipUseCost=true の次アビリティバフを見つけて true を返す
    [Test]
    public void WillSelfSkipUseCost_普通のバフの後ろにある次アビリティバフを見つけてtrue()
    {
        _f.Apply(_f.User, _f.CreateBuff("加速"));
        _f.Apply(_f.User, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));

        Assert.IsTrue(_f.Context().WillSelfSkipUseCost());
    }

    // ---- 最初の NextAbilityBuffDataAsset だけを見る(AbilityExecutor と同じ見方) ----

    // 次アビリティバフが2つ付いているとき、最初(SkipUseCost=false)の値を返し、後ろ(true)は見ない
    [Test]
    public void WillSelfSkipUseCost_次アビリティバフが2つなら最初のfalseを返す()
    {
        _f.Apply(_f.User, CreateNextAbilityBuff("倍率だけのバフ", skipUseCost: false));
        _f.Apply(_f.User, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));

        Assert.IsFalse(_f.Context().WillSelfSkipUseCost());
    }

    // 次アビリティバフが2つ付いているとき、最初(SkipUseCost=true)の値を返す(順序を入れ替えた対照)
    [Test]
    public void WillSelfSkipUseCost_次アビリティバフが2つなら最初のtrueを返す()
    {
        _f.Apply(_f.User, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));
        _f.Apply(_f.User, CreateNextAbilityBuff("倍率だけのバフ", skipUseCost: false));

        Assert.IsTrue(_f.Context().WillSelfSkipUseCost());
    }

    // ---- 使用者(Self)だけを見る ----

    // 味方に大地の魔力が付いていても、使用者に付いていなければ false
    [Test]
    public void WillSelfSkipUseCost_味方にだけ付いていても使用者のcontextではfalse()
    {
        _f.Apply(_f.Ally, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));

        Assert.IsFalse(_f.Context(_f.User).WillSelfSkipUseCost());
    }

    // 味方に大地の魔力が付いていれば、その味方を使用者にしたcontextでは true
    [Test]
    public void WillSelfSkipUseCost_付いているキャラを使用者にしたcontextではtrue()
    {
        _f.Apply(_f.Ally, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));

        Assert.IsTrue(_f.Context(_f.Ally).WillSelfSkipUseCost());
    }

    // 敵に大地の魔力が付いていても、使用者(味方)のcontextでは false
    [Test]
    public void WillSelfSkipUseCost_敵にだけ付いていても使用者のcontextではfalse()
    {
        _f.Apply(_f.Enemies[0], CreateNextAbilityBuff("大地の魔力", skipUseCost: true));

        Assert.IsFalse(_f.Context().WillSelfSkipUseCost());
    }

    // ---- 状態の変化 ----

    // 大地の魔力を付けてアビリティを1回使う(解除される)と、その後のcontextでは false
    [Test]
    public void WillSelfSkipUseCost_アビリティを使って解除された後はfalse()
    {
        _f.Apply(_f.User, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));
        Assert.IsTrue(_f.Context().WillSelfSkipUseCost(), "事前条件として使う前はtrueであること");

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.IsFalse(_f.Context().WillSelfSkipUseCost());
    }

    // true を返すときは、実際に次の1回で AbilityExecutor が使用回数を減らさない(判定の見方が実行と一致している)
    [Test]
    public void WillSelfSkipUseCost_trueのとき実際に次の1回で残り回数が減らない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.Apply(_f.User, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));
        Assert.IsTrue(_f.Context().WillSelfSkipUseCost(), "事前条件としてtrueであること");

        _f.Execute(ability);

        Assert.AreEqual(3, _f.Remaining(ability));
    }

    // IAbilityContext 越し(インターフェースの型)でも AbilityContext の判定が使われる(既定実装の false に落ちない)
    [Test]
    public void WillSelfSkipUseCost_IAbilityContext越しでもAbilityContextの判定が使われる()
    {
        _f.Apply(_f.User, CreateNextAbilityBuff("大地の魔力", skipUseCost: true));
        IAbilityContext context = _f.Context();

        Assert.IsTrue(context.WillSelfSkipUseCost());
    }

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

    // 既定実装だけを使う(WillSelfSkipUseCostを実装しない)文脈
    class DefaultOnlyContext : IAbilityContext
    {
        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies => new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies => new List<ICharacterBuffState>();
        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 0;
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
