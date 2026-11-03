using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// 回復量の式(チケット#366「ダメージ・回復量の計算式の変更」の仕様節)の検証。
//   回復量 = max(0, Power × (使用者のAttack / 使用者の素のAttack))。最後に四捨五入して整数にする
//   対象のDefense・耐性は見ない。最大HPでの頭打ちはこれまでどおりHP反映時に行う
//   端の扱い: 素のAttackが0以下ならAttackの比は1倍
// 期待値はすべて仕様の式から手で計算した値。四捨五入の .5 ちょうど(銀行丸めとの差が出る値)は避けて組む。
// 使用者=味方0(回復する側)、対象=味方1(回復される側)。単体回復(SingleAlly)で対象を選んで撃つ
public class AbilityExecutor_HealFormula_Test
{
    const float BaseAttack = 80f;

    FormulaBattleFixture _f;
    CharacterStatus _healer;
    CharacterStatus _ally;

    [TearDown]
    public void TearDown() => _f?.Dispose();

    void Setup(float healerBaseAttack = BaseAttack, float allyBaseAttack = 50f)
    {
        _f = FormulaBattleFixture.Create(new[] { healerBaseAttack, allyBaseAttack }, new[] { 0f });
        _healer = _f.Players[0];
        _ally = _f.Players[1];
    }

    int HealOnce(AbilityDataAsset heal)
    {
        var request = _f.Execute(heal, _healer, selectedTarget: _ally);
        var entry = request.Hits[0].TargetDamages.FirstOrDefault(d => d.Target == _ally);
        Assert.IsNotNull(entry.Target, "前提: 対象の味方が回復の内訳に無い");
        Assert.IsTrue(entry.IsHeal, "前提: 回復の内訳になっていない");
        return entry.Damage;
    }

    // ---- 式の各因子 ----

    // Attackの比とPowerで、1発の回復量が仕様の式どおりになる
    // (素のAttack, 今のAttack, Power) → 期待回復量
    [TestCase(80f, 80f, 60f, ExpectedResult = 60, TestName = "数値例_回復技Power60を素のAttackで使うと60回復")]
    [TestCase(10f, 10f, 60f, ExpectedResult = 60, TestName = "素のAttackが小さいキャラでも素のAttackならPowerどおり")]
    [TestCase(80f, 96f, 60f, ExpectedResult = 72, TestName = "Attackが素の1点2倍なら回復量も1点2倍")]
    [TestCase(80f, 40f, 60f, ExpectedResult = 30, TestName = "Attackが素の半分なら回復量も半分")]
    [TestCase(80f, 0f, 60f, ExpectedResult = 0, TestName = "Attackが0なら回復量0")]
    [TestCase(80f, -40f, 60f, ExpectedResult = 0, TestName = "Attackが負でも回復量は負にならず0")]
    [TestCase(0f, 0f, 60f, ExpectedResult = 60, TestName = "端_素のAttackが0ならAttackの比は1倍")]
    [TestCase(0f, 30f, 60f, ExpectedResult = 60, TestName = "端_素のAttackが0ならAttackが上がっていても比は1倍")]
    [TestCase(-10f, -10f, 60f, ExpectedResult = 60, TestName = "端_素のAttackが負ならAttackの比は1倍")]
    [TestCase(80f, 80f, 0f, ExpectedResult = 0, TestName = "Power0なら回復量0")]
    [TestCase(80f, 80f, -10f, ExpectedResult = 0, TestName = "Powerが負でも回復量は負にならず0")]
    [TestCase(80f, 80f, 10.4f, ExpectedResult = 10, TestName = "回復量の端数が0点5未満なら切り捨て")]
    [TestCase(80f, 80f, 10.6f, ExpectedResult = 11, TestName = "回復量の端数が0点5より大きければ切り上げ")]
    [TestCase(3f, 4f, 10f, ExpectedResult = 13, TestName = "Attackの比で生じた端数も丸める_10×4÷3は13")]
    public int Execute_1発の回復量が仕様の式どおりになる(float healerBaseAttack, float healerAttack, float power)
    {
        Setup(healerBaseAttack);
        _healer.Attack = healerAttack;

        return HealOnce(_f.CreateHeal(power, AbilityTarget.SingleAlly));
    }

    // ---- 見ないもの ----

    // 対象のDefenseは回復量に影響しない(Defense 0・22・255・300 のどれでも60)
    [TestCase(0f)]
    [TestCase(22f)]
    [TestCase(255f)]
    [TestCase(300f)]
    public void Execute_対象のDefenseは回復量に影響しない(float allyDefense)
    {
        Setup();
        _ally.Defense = allyDefense;

        Assert.AreEqual(60, HealOnce(_f.CreateHeal(60f, AbilityTarget.SingleAlly)));
    }

    // 対象の属性耐性・攻撃属性耐性は回復量に影響しない(火属性の回復を、火耐性0.5・魔法耐性0.5の味方に撃っても60)
    [Test]
    public void Execute_対象の属性耐性と攻撃属性耐性は回復量に影響しない()
    {
        Setup();
        _ally.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.5f } };
        _ally.AttackTypeResistance = new List<AttackTypeResistanceEntry> { new() { Type = AttackType.Magic, Value = 0.5f } };

        Assert.AreEqual(60, HealOnce(_f.CreateHeal(60f, AbilityTarget.SingleAlly, AttributeType.Fire)));
    }

    // Attackの比は回復する側のもので、回復される側のAttackの増減は関係しない
    [Test]
    public void Execute_回復される側のAttackの増減は回復量に影響しない()
    {
        Setup();
        _ally.Attack = 100f; // 素の50の2倍

        Assert.AreEqual(60, HealOnce(_f.CreateHeal(60f, AbilityTarget.SingleAlly)));
    }

    // 回復量の式に与ダメージ倍率は入らない(回復する側に与ダメージダウンが付いていても60)
    [Test]
    public void Execute_回復する側の与ダメージ倍率は回復量に掛からない()
    {
        Setup();
        _f.Give(_healer, _f.CreateDamageDealtDown(0.03f), _f.Enemies[0]);

        Assert.AreEqual(60, HealOnce(_f.CreateHeal(60f, AbilityTarget.SingleAlly)));
    }

    // 回復量の式に被ダメージ軽減は入らない(回復される側に気合が付いていても60)
    [Test]
    public void Execute_回復される側の被ダメージ軽減は回復量に掛からない()
    {
        Setup();
        _f.Give(_ally, _f.CreateReduction(0.3f));

        Assert.AreEqual(60, HealOnce(_f.CreateHeal(60f, AbilityTarget.SingleAlly)));
    }

    // 回復量の式にクリティカルは入らない(クリティカル率100%でも乱数を引かず、60のまま)
    [Test]
    public void Execute_回復にはクリティカルが掛からない()
    {
        Setup();
        _f.Give(_healer, _f.CreateCriticalRate(1f));

        var request = _f.Execute(_f.CreateHeal(60f, AbilityTarget.SingleAlly), _healer, selectedTarget: _ally, random: new CriticalRollSource(new int[0]));

        Assert.AreEqual(60, FormulaBattleFixture.AmountOf(request, 0, _ally));
    }

    // ---- 全体回復・HPへの反映 ----

    // 全体回復は、味方全員に回復する側のAttackの比で同じ量(72)が入る
    [Test]
    public void Execute_全体回復は味方全員に同じ回復量が入る()
    {
        Setup();
        _healer.Attack = 96f;
        _ally.Defense = 300f;

        var request = _f.Execute(_f.CreateHeal(60f, AbilityTarget.AllAlly), _healer);

        Assert.AreEqual(72, FormulaBattleFixture.AmountOf(request, 0, _healer), "回復する本人");
        Assert.AreEqual(72, FormulaBattleFixture.AmountOf(request, 0, _ally), "Defense300の味方");
    }

    // 最大HPでの頭打ちはHP反映時に行う: 表示の回復量は計算値(60)のまま、HPは最大HP(1000)で止まる
    [Test]
    public void NotifyHit_回復量は計算値のままHPは最大HPで頭打ちになる()
    {
        Setup();
        _ally.SetCurrentHp(FormulaBattleFixture.Hp - 20);
        var state = new AbilityMotionState();
        var request = _f.Execute(_f.CreateHeal(60f, AbilityTarget.SingleAlly), _healer, state, _ally);

        state.NotifyHit();

        Assert.AreEqual(60, FormulaBattleFixture.AmountOf(request, 0, _ally), "表示の回復量");
        Assert.AreEqual(FormulaBattleFixture.Hp, _ally.CurrentHp.CurrentValue, "HP");
    }

    // 最大HPに届かないときは、式どおりの回復量(72)だけHPが増える
    [Test]
    public void NotifyHit_最大HPに届かなければ式どおりの量だけHPが増える()
    {
        Setup();
        _healer.Attack = 96f;
        _ally.SetCurrentHp(500);
        var state = new AbilityMotionState();
        _f.Execute(_f.CreateHeal(60f, AbilityTarget.SingleAlly), _healer, state, _ally);

        state.NotifyHit();

        Assert.AreEqual(572, _ally.CurrentHp.CurrentValue);
    }
}
