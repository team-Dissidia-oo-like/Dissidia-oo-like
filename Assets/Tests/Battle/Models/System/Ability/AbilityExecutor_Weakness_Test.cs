using System.Linq;
using NUnit.Framework;

// 弱点の印: AbilityExecutor.Execute が、相手チームに当たったヒットのうち属性が弱点のものに、ヒットの内訳へ弱点の印(IsWeakness)を付けることの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/アビリティ実行.md「属性弱点」・全体の流れ・登場クラス AbilityHitTargetDamage/CharacterStatus、
//       設計判断/アビリティ実行.md D-224(IsWeakTo が弱点の唯一の定義。無属性は弱点にならない)・D-225(弱点は技を選んだ時点の耐性で決め、ヒットの内訳に載せる)・
//       D-188(かばう。かばわれたときは攻撃を受けるかばうキャラの耐性で見る)
// 設計書から決めきれず、こう仮定した点:
// - AbilityHitTargetDamage.IsWeakness は bool のフィールド/プロパティ(IsCritical と同じ形)
// - 守備力でダメージが0になるヒットの印は「ダメージが0のヒットも数える」ので立つ(クリティカルの0ダメージとは違い、設計書に明記がある)
// 共通の数値: 使用者の攻撃力20・威力20・対象の守備力0 → 耐性0の1発は40。耐性-0.5(弱点)なら 1−(−0.5)=1.5倍で60
public class AbilityExecutor_Weakness_Test
{
    CriticalBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _user;   // 攻撃する側(味方0)
    CharacterStatus _t0;     // 敵0
    CharacterStatus _t1;     // 敵1
    CharacterStatus _ally1;  // 味方1
    CharacterStatus _ally2;  // 味方2

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 3, enemyCount: 2);
        _state = new AbilityMotionState();
        _user = _f.Players[0];
        _ally1 = _f.Players[1];
        _ally2 = _f.Players[2];
        _t0 = _f.Enemies[0];
        _t1 = _f.Enemies[1];
        foreach (var character in _f.Characters)
        {
            character.Attack = CriticalBattleFixture.UserAttack;
        }
        _f.Base.AssertParticipants(_user, _ally1, _ally2, _t0, _t1);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- 弱点の判定(耐性の値) ----

    // 耐性が負の属性で攻撃すると、そのヒットに弱点の印が付く
    [Test]
    public void Execute_耐性が負の属性で攻撃すると弱点の印が付く()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // 耐性がちょうど0なら弱点ではなく、印は付かない(境界)
    [Test]
    public void Execute_耐性がちょうど0なら印は付かない()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, 0f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // 耐性が正(半減など)なら印は付かない
    [Test]
    public void Execute_耐性が正なら印は付かない()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, 0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // 耐性を持たない(未設定=0)対象への攻撃に、印は付かない
    [Test]
    public void Execute_耐性が未設定なら印は付かない()
    {
        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // 別の属性だけが弱点のとき、使った属性が弱点でなければ印は付かない
    [Test]
    public void Execute_使った属性ではない別の属性が弱点でも印は付かない()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Water, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // 攻撃タイプの耐性が負でも、属性の弱点ではないので印は付かない
    [Test]
    public void Execute_攻撃タイプの耐性が負でも印は付かない()
    {
        _t0.AttackTypeResistance.Add(new AttackTypeResistanceEntry { Type = AttackType.Melee, Value = -0.5f });

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // 無属性の攻撃は、無属性の耐性が負でも弱点を突いたことにならない(D-224)。全属性の耐性が負でも同じ
    [Test]
    public void Execute_無属性の攻撃は耐性が負でも印は付かない()
    {
        WeaknessTestHelper.SetAllResistances(_t0, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.None), _user, _state, _t0);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // 弱点専用の倍率は無い: 耐性-0.5なら耐性の式のとおり1.5倍(40 → 60)、-1なら2倍(80)
    [TestCase(-0.5f, 60)]
    [TestCase(-1f, 80)]
    public void Execute_弱点のダメージは耐性の式のままで専用の倍率は掛からない(float resistance, int expectedDamage)
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, resistance);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        Assert.AreEqual(expectedDamage, CriticalBattleFixture.HitOf(request, 0, _t0).Damage);
    }

    // ---- 「突いた」の単位 ----

    // 多段ヒットの単体攻撃では、弱点の対象に当たったすべてのヒットに印が付く
    [Test]
    public void Execute_多段ヒットでは全ヒットに印が付く()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire, attackCount: 3), _user, _state, _t0);

        CollectionAssert.AreEqual(new[] { true, true, true }, request.Hits.Select(h => h.TargetDamages.Single(d => d.Target == _t0).IsWeakness).ToArray());
    }

    // 全体攻撃では、弱点の敵のぶんだけに印が付き、弱点でない敵のぶんには付かない(誰か1体が弱点なら突いたことになる)
    [Test]
    public void Execute_全体攻撃では弱点の敵のぶんだけに印が付く()
    {
        WeaknessTestHelper.SetResistance(_t1, AttributeType.Fire, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire, AbilityTarget.All), _user, _state);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness, "弱点でない敵");
        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t1).IsWeakness, "弱点の敵");
    }

    // 全体攻撃で、どの敵も弱点でなければ、どのぶんにも印は付かない
    [Test]
    public void Execute_全体攻撃でどの敵も弱点でなければ印は付かない()
    {
        var request = _f.Execute(AttackOf(AttributeType.Fire, AbilityTarget.All), _user, _state);

        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsWeakness));
    }

    // 守備力が高くダメージが0になるヒットでも、弱点なら印が付く(ダメージが0のヒットも数える)
    [Test]
    public void Execute_ダメージが0のヒットでも弱点なら印が付く()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);
        _t0.Defense = 1000f;

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        var hit = CriticalBattleFixture.HitOf(request, 0, _t0);
        Assert.AreEqual(0, hit.Damage, "前提: ダメージが0のはず");
        Assert.IsTrue(hit.IsWeakness);
    }

    // 敵が味方を攻撃する場合も同じ仕組みで印が付く(チームを問わない。弱点を持つ味方への攻撃)
    [Test]
    public void Execute_敵の攻撃でも弱点の味方に印が付く()
    {
        WeaknessTestHelper.SetResistance(_ally1, AttributeType.Fire, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _t0, _state, _ally1);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _ally1).IsWeakness);
    }

    // ---- 味方への技 ----

    // 味方への回復は、味方が使った属性の弱点でも印を付けない(相手チームに当たったヒットだけを数える)
    [Test]
    public void Execute_味方への回復は弱点の味方がいても印が付かない()
    {
        foreach (var ally in new[] { _user, _ally1, _ally2 })
        {
            WeaknessTestHelper.SetResistance(ally, AttributeType.Fire, -0.5f);
        }
        var heal = _f.Base.CreateAbility(AbilityTarget.AllAlly, power: 10f, attackCount: 1, attribute: AttributeType.Fire);
        heal.EffectType = AbilityEffectType.Heal;

        var request = _f.Execute(heal, _user, _state);

        Assert.IsTrue(request.Hits.SelectMany(h => h.TargetDamages).All(d => d.IsHeal), "前提: 回復のヒットだけのはず");
        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsWeakness));
    }

    // ---- かばう ----

    // かばわれたときは、攻撃を受けるかばうキャラの耐性で見る: かばうキャラが弱点なら、かばうキャラのぶんに印が付く
    [Test]
    public void Execute_かばうキャラが弱点ならかばうキャラのぶんに印が付く()
    {
        var knight = _ally2;
        _f.Give(_ally1, _f.CreateCoverBuff(), knight);
        WeaknessTestHelper.SetResistance(knight, AttributeType.Fire, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _t0, _state, _ally1);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, knight).IsWeakness);
    }

    // かばわれた味方が弱点でも、実際に攻撃を受けるかばうキャラが弱点でなければ印は付かない
    [Test]
    public void Execute_かばわれた味方が弱点でもかばうキャラが弱点でなければ印は付かない()
    {
        var knight = _ally2;
        _f.Give(_ally1, _f.CreateCoverBuff(), knight);
        WeaknessTestHelper.SetResistance(_ally1, AttributeType.Fire, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _t0, _state, _ally1);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, knight).IsWeakness);
        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.Target == _ally1), "前提: 狙われた味方には何も起きない");
    }

    // ---- 技を選んだ時点で決まる ----

    // 技を選んだ後(Execute の後)に耐性が変わっても、その技の印は変わらない(弱点だった技は印を保つ)
    [Test]
    public void Execute_選んだ後に弱点でなくなっても印は変わらない()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);
        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, 0.5f);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // 技を選んだ後に弱点になっても、その技の印は付かないまま
    [Test]
    public void Execute_選んだ後に弱点になっても印は付かない()
    {
        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsWeakness);
    }

    // ---- クリティカルとの関係 ----

    // クリティカルと弱点は独立: 同じヒットに両方の印が付き、ダメージは両方の倍率が掛かる(40 × 1.5(弱点) × 1.5(クリティカル) = 90)
    [Test]
    public void Execute_クリティカルと弱点は同じヒットに両方付く()
    {
        _f.Give(_user, _f.CreateCriticalRateBuff("率", 0.4f, onlyWhenTargetHasNoBuffs: false));
        _f.Random.Enqueue(0);
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        var hit = CriticalBattleFixture.HitOf(request, 0, _t0);
        Assert.IsTrue(hit.IsCritical);
        Assert.IsTrue(hit.IsWeakness);
        Assert.AreEqual(90, hit.Damage);
    }

    // クリティカルでない弱点のヒットは、弱点の印だけが付く
    [Test]
    public void Execute_クリティカルでない弱点のヒットは弱点の印だけが付く()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);

        var request = _f.Execute(AttackOf(AttributeType.Fire), _user, _state, _t0);

        var hit = CriticalBattleFixture.HitOf(request, 0, _t0);
        Assert.IsFalse(hit.IsCritical);
        Assert.IsTrue(hit.IsWeakness);
    }

    AbilityDataAsset AttackOf(AttributeType attribute, AbilityTarget target = AbilityTarget.Single, int attackCount = 1) =>
        _f.Base.CreateAbility(target, CriticalBattleFixture.Power, attackCount, attribute);
}
