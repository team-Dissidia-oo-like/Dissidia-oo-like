using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// 固定ダメージの技(AbilityDataAsset.IsFixedDamage = true。ボルテージャーのグラビティ)の1ヒットのダメージの検証。
// 通常の攻撃(Execute)・反撃(ExecuteCounter)を扱う。予測は AbilityExecutor_PredictFixedDamage_Test。
// 根拠: Notionチケット#424「グラビティを固定ダメージにする 実装」の実装方針
//   - 掛かる(使用者側): 攻撃力の増減(Attack / 素のAttack)・加速の攻撃倍率・与ダメージ倍率・大地の魔力など次の技への倍率・アドレナリン
//   - 掛かる(対象側): 被ダメージが増える効果(DamageTakenMultiplier > 1)
//   - 無視する: 対象の防御・属性耐性・攻撃タイプ耐性、被ダメージが減る効果(DamageTakenMultiplier < 1)。1ヒットで解除される軽減(気合)も使わず解除もしない
//   - クリティカルは判定しない。弱点の印は付けない。端数は切り捨て
//   例: 威力150・攻撃力が素のまま・バフ無しなら防御・耐性によらず150。被ダメ×1.5のデバフで225、被ダメ×0.5の軽減があっても150
// 方針から決めきれず、こう仮定した点:
// - IsFixedDamage は AbilityDataAsset の public bool フィールド(またはsetter付きプロパティ)で、テストから代入できる
// 使用者の効果(加速など)が掛かることは、方針の数値例に無い倍率なので、ダメージ値を直接書かずに
// 「防御100(基準)・耐性なしの相手に撃った通常の技」と同じ値になることで確かめる(その相手では通常の式も防御・耐性の倍率が1になるため)
public class AbilityExecutor_FixedDamage_Test
{
    const float UserBaseAttack = 80f;
    const float Power = 150f;
    const int FixedDamage = 150;

    FormulaBattleFixture _f;
    HyoizanDebuffTestAssets _hyoizan;
    readonly List<Object> _created = new();
    CharacterStatus _user;      // 撃つ側(味方0、素の攻撃力80)
    CharacterStatus _tough;     // 防御・耐性の高い相手(敵0)
    CharacterStatus _benchmark; // 防御100・耐性なしの相手(敵1)。通常の技との比較に使う

    [SetUp]
    public void SetUp()
    {
        _f = FormulaBattleFixture.Create(new[] { UserBaseAttack }, new[] { 0f, 0f });
        _hyoizan = new HyoizanDebuffTestAssets();
        _user = _f.Players[0];
        _tough = _f.Enemies[0];
        _benchmark = _f.Enemies[1];
        _tough.Defense = 200f;
        _tough.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.5f },
        };
        _tough.AttackTypeResistance = new List<AttackTypeResistanceEntry>
        {
            new AttackTypeResistanceEntry { Type = AttackType.Magic, Value = 0.5f },
        };
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        _created.Clear();
        _hyoizan.Dispose();
        _f.Dispose();
    }

    // ---- 方針の数値例 ----

    // 威力150・攻撃力が素のまま・バフ無し・防御100(基準)の相手なら、ダメージは150
    [Test]
    public void Execute_威力150を素の攻撃力で基準の相手に撃つと150()
    {
        Assert.AreEqual(FixedDamage, DamageOnce(CreateFixed(), _benchmark));
    }

    // ---- 対象の防御・耐性を無視する ----

    // 対象の防御がいくつでも、ダメージは威力どおり150(通常の式なら防御0で246、256以上で0になる値)
    [TestCase(0f, TestName = "Execute_防御0の相手にも150")]
    [TestCase(100f, TestName = "Execute_防御100の相手にも150")]
    [TestCase(255f, TestName = "Execute_境界_防御255の相手にも150")]
    [TestCase(256f, TestName = "Execute_境界_防御256の相手にも150")]
    [TestCase(300f, TestName = "Execute_防御が256を超える相手にも150")]
    public void Execute_対象の防御によらず威力どおりになる(float defense)
    {
        _benchmark.Defense = defense;

        Assert.AreEqual(FixedDamage, DamageOnce(CreateFixed(), _benchmark));
    }

    // 技の属性に対する対象の耐性がいくつでも(耐える・弱点のどちらでも)、ダメージは150
    [TestCase(0.5f, TestName = "Execute_属性耐性がプラスの相手にも150")]
    [TestCase(-0.5f, TestName = "Execute_属性耐性がマイナスの弱点の相手にも150")]
    [TestCase(1f, TestName = "Execute_境界_属性を完全に無効化する相手にも150")]
    public void Execute_対象の属性耐性によらず威力どおりになる(float resistance)
    {
        _benchmark.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = resistance },
        };

        Assert.AreEqual(FixedDamage, DamageOnce(CreateFixed(attribute: AttributeType.Fire), _benchmark));
    }

    // 攻撃タイプ(魔法)に対する対象の耐性がいくつでも、ダメージは150
    [TestCase(0.5f, TestName = "Execute_魔法耐性がある相手にも150")]
    [TestCase(1f, TestName = "Execute_境界_魔法を完全に無効化する相手にも150")]
    public void Execute_対象の攻撃タイプ耐性によらず威力どおりになる(float resistance)
    {
        _benchmark.AttackTypeResistance = new List<AttackTypeResistanceEntry>
        {
            new AttackTypeResistanceEntry { Type = AttackType.Magic, Value = resistance },
        };

        Assert.AreEqual(FixedDamage, DamageOnce(CreateFixed(attackType: AttackType.Magic), _benchmark));
    }

    // 防御200・火耐性0.5・魔法耐性0.5を同時に持つ相手にも、ダメージは150
    [Test]
    public void Execute_防御と耐性をすべて持つ相手にも150()
    {
        Assert.AreEqual(FixedDamage, DamageOnce(CreateToughFixed(), _tough));
    }

    // ---- 使用者の攻撃力の増減は掛かる ----

    // 使用者の攻撃力の増減(Attack / 素のAttack)は掛かる: 素80→96(1.2倍)で180、40(0.5倍)で75、0で0
    [TestCase(96f, 180, TestName = "Execute_攻撃力が素の1点2倍なら180")]
    [TestCase(40f, 75, TestName = "Execute_攻撃力が素の半分なら75")]
    [TestCase(0f, 0, TestName = "Execute_境界_攻撃力が0なら0")]
    public void Execute_使用者の攻撃力の増減が掛かる(float attack, int expected)
    {
        _user.Attack = attack;

        Assert.AreEqual(expected, DamageOnce(CreateToughFixed(), _tough));
    }

    // 端数は切り捨てる: 攻撃力81(素80)なら 150 × 81 / 80 = 151.875 → 151
    [Test]
    public void Execute_端数は切り捨てる()
    {
        _user.Attack = 81f;

        Assert.AreEqual(151, DamageOnce(CreateToughFixed(), _tough));
    }

    // ---- 使用者の効果の倍率は掛かる ----

    // 加速の攻撃倍率は掛かる(防御100・耐性なしの相手に撃った通常の技と同じ値になる)
    [Test]
    public void Execute_加速の攻撃倍率が掛かる()
    {
        var voltage = Track(ScriptableObject.CreateInstance<SpecialParameterDataAsset>());
        voltage.Name = "ボルテージ";
        voltage.InitialValue = 0;
        voltage.MaxValue = 10;
        _f.SpecialParameterManager.Register(_user.Id, voltage);
        _f.SpecialParameterManager.Increment(_user.Id, voltage, 4);
        var acceleration = Track(ScriptableObject.CreateInstance<AccelerationBuffDataAsset>());
        acceleration.Name = "加速";
        acceleration.DurationTurns = 3;
        acceleration.Frame = EffectFrame.Silver;
        acceleration.Category = BuffCategory.Other;
        acceleration.Voltage = voltage;
        _f.Give(_user, acceleration);

        var reference = DamageOnce(CreateReference(), _benchmark);
        Assert.AreNotEqual(FixedDamage, reference, "前提: 加速の倍率が通常の技に掛かっていない");

        Assert.AreEqual(reference, DamageOnce(CreateToughFixed(), _tough));
    }

    // 使用者の与ダメージ倍率(与ダメ20%減のデバフ)は掛かる(防御100・耐性なしの相手に撃った通常の技と同じ値になる)
    [Test]
    public void Execute_使用者の与ダメージ倍率が掛かる()
    {
        _f.Give(_user, _hyoizan.Create("与ダメダウン", 0.2f, 0f, AttributeType.Water, 0f), _tough);

        var reference = DamageOnce(CreateReference(), _benchmark);
        Assert.AreNotEqual(FixedDamage, reference, "前提: 与ダメージ倍率が通常の技に掛かっていない");

        Assert.AreEqual(reference, DamageOnce(CreateToughFixed(), _tough));
    }

    // 大地の魔力(次の技への倍率)は掛かる(防御100・耐性なしの相手に撃った通常の技と同じ値になる)
    [Test]
    public void Execute_大地の魔力の倍率が掛かる()
    {
        _f.Give(_user, _f.CreateNextAbility(1.5f));
        var reference = FormulaBattleFixture.AmountOf(
            _f.Execute(CreateReference(), _user, selectedTarget: _benchmark, abilityUseManager: new AbilityUseManager()), 0, _benchmark);
        Assert.AreNotEqual(FixedDamage, reference, "前提: 大地の魔力が通常の技に掛かっていない");

        _f.Give(_user, _f.CreateNextAbility(1.5f));
        var actual = FormulaBattleFixture.AmountOf(
            _f.Execute(CreateToughFixed(), _user, selectedTarget: _tough, abilityUseManager: new AbilityUseManager()), 0, _tough);

        Assert.AreEqual(reference, actual);
    }

    // アドレナリン(何発目かで変わる倍率)は掛かる。3発それぞれが、防御100・耐性なしの相手に撃った通常の技と同じ値になる
    [Test]
    public void Execute_アドレナリンの倍率が発ごとに掛かる()
    {
        var adrenaline = Track(ScriptableObject.CreateInstance<AdrenalineBuffDataAsset>());
        adrenaline.Name = "アドレナリン";
        adrenaline.DurationTurns = 3;
        adrenaline.Frame = EffectFrame.Silver;
        adrenaline.Category = BuffCategory.Other;
        adrenaline.DamageRatePerHit = 0.05f;
        _f.Give(_user, adrenaline);

        var reference = Damages(_f.Execute(CreateReference(attackCount: 3), _user, selectedTarget: _benchmark), _benchmark);
        Assert.IsTrue(reference.Any(d => d != FixedDamage), "前提: アドレナリンが通常の技に掛かっていない");

        CollectionAssert.AreEqual(reference, Damages(_f.Execute(CreateToughFixed(attackCount: 3), _user, selectedTarget: _tough), _tough));
    }

    // ---- 対象の被ダメージ倍率: 増えるものだけ掛かる ----

    // 対象に被ダメージ×1.5のデバフがあれば、225になる
    [Test]
    public void Execute_被ダメージが増えるデバフは掛かる()
    {
        _f.Give(_tough, CreateDamageTakenUp(0.5f), _user);

        Assert.AreEqual(225, DamageOnce(CreateToughFixed(), _tough));
    }

    // 対象に被ダメージ×0.5の軽減(解除されないもの)があっても、150のまま
    [Test]
    public void Execute_被ダメージが減る軽減は無視する()
    {
        _f.Give(_tough, _f.CreateReduction(0.5f, consumedByHit: false));

        Assert.AreEqual(FixedDamage, DamageOnce(CreateToughFixed(), _tough));
    }

    // 被ダメージ×1.5のデバフと×0.5の軽減を両方持つ相手には、増える方だけが掛かって225
    [Test]
    public void Execute_被ダメージの増と減を両方持つ相手には増える方だけ掛かる()
    {
        _f.Give(_tough, CreateDamageTakenUp(0.5f), _user);
        _f.Give(_tough, _f.CreateReduction(0.5f, consumedByHit: false));

        Assert.AreEqual(225, DamageOnce(CreateToughFixed(), _tough));
    }

    // 1ヒットで解除される軽減(気合)を持つ相手にも、150のまま
    [Test]
    public void Execute_気合の軽減は掛からない()
    {
        _f.Give(_tough, _f.CreateReduction(0.3f, consumedByHit: true));

        Assert.AreEqual(FixedDamage, DamageOnce(CreateToughFixed(), _tough));
    }

    // 多段でも、気合を持つ相手への全ヒットが150(どのヒットにも気合を使わない)
    [Test]
    public void Execute_多段でも気合をどのヒットにも使わない()
    {
        _f.Give(_tough, _f.CreateReduction(0.3f, consumedByHit: true));

        var request = _f.Execute(CreateToughFixed(attackCount: 2), _user, selectedTarget: _tough);

        CollectionAssert.AreEqual(new[] { FixedDamage, FixedDamage }, Damages(request, _tough));
    }

    // 固定ダメージの技が当たっても(HPへ反映しても)、気合は解除されず後の攻撃のために残る
    [Test]
    public void Execute_ヒットを反映しても気合は解除されない()
    {
        var focus = _f.CreateReduction(0.3f, consumedByHit: true);
        _f.Give(_tough, focus);
        var state = new AbilityMotionState();
        _f.Execute(CreateToughFixed(), _user, state, _tough);

        state.NotifyHit();

        Assert.IsTrue(_f.Manager.GetActiveEffects(_tough.Id).Any(e => e.Asset == focus));
    }

    // 固定ダメージの技を受けた後も気合が残っているので、続けて受けた通常の技は気合で軽減される
    [Test]
    public void Execute_固定ダメージの後に受けた通常の技には気合が効く()
    {
        var withoutFocus = DamageOnce(CreateReference(), _benchmark);
        _f.Give(_benchmark, _f.CreateReduction(0.3f, consumedByHit: true));
        var state = new AbilityMotionState();
        _f.Execute(CreateFixed(), _user, state, _benchmark);
        state.NotifyHit();

        var afterFixed = DamageOnce(CreateReference(), _benchmark);

        Assert.Less(afterFixed, withoutFocus);
    }

    // ---- クリティカル・弱点 ----

    // クリティカル率100%でも、クリティカルにならない
    [Test]
    public void Execute_クリティカル率100パーセントでもクリティカルにならない()
    {
        _f.Give(_user, _f.CreateCriticalRate(1f));

        var request = _f.Execute(CreateToughFixed(), _user, selectedTarget: _tough, random: new CriticalRollSource(new[] { 0 }));

        Assert.IsFalse(HitOf(request, 0, _tough).IsCritical);
    }

    // クリティカル率100%でも、ダメージは1.5倍されず150
    [Test]
    public void Execute_クリティカル率100パーセントでもダメージは1点5倍されない()
    {
        _f.Give(_user, _f.CreateCriticalRate(1f));

        var request = _f.Execute(CreateToughFixed(), _user, selectedTarget: _tough, random: new CriticalRollSource(new[] { 0 }));

        Assert.AreEqual(FixedDamage, HitOf(request, 0, _tough).Damage);
    }

    // クリティカルの判定をしないので、クリティカル用の乱数を引かない
    [Test]
    public void Execute_クリティカルの乱数を引かない()
    {
        _f.Give(_user, _f.CreateCriticalRate(1f));
        var random = new CriticalRollSource(new[] { 0 });

        _f.Execute(CreateToughFixed(), _user, selectedTarget: _tough, random: random);

        Assert.IsEmpty(random.Calls);
    }

    // 技の属性が弱点(耐性マイナス)の相手でも、弱点の印は付かない
    [Test]
    public void Execute_弱点の相手でも弱点の印は付かない()
    {
        _tough.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = -0.5f },
        };
        Assert.IsTrue(_tough.IsWeakTo(AttributeType.Fire), "前提: 火が弱点になっていない");

        var request = _f.Execute(CreateToughFixed(), _user, selectedTarget: _tough);

        Assert.IsFalse(HitOf(request, 0, _tough).IsWeakness);
    }

    // ---- 全体攻撃 ----

    // 全体攻撃では、防御・耐性の違う相手のどちらにも150
    [Test]
    public void Execute_全体攻撃は防御と耐性の違う相手のどちらにも150()
    {
        var request = _f.Execute(CreateFixed(target: AbilityTarget.All, attribute: AttributeType.Fire), _user, selectedTarget: _tough);

        Assert.AreEqual(FixedDamage, HitOf(request, 0, _tough).Damage, "防御・耐性の高い相手");
        Assert.AreEqual(FixedDamage, HitOf(request, 0, _benchmark).Damage, "基準の相手");
    }

    // ---- 反撃 ----

    // 固定ダメージの技を反撃として撃っても、相手の防御・耐性を無視して150
    [Test]
    public void ExecuteCounter_固定ダメージの反撃も防御と耐性を無視する()
    {
        var request = _f.ExecuteCounter(CreateToughFixed(), _user, _tough);

        Assert.AreEqual(FixedDamage, FormulaBattleFixture.AmountOf(request, 0, _tough));
    }

    // ---- 固定でない技は今までどおり ----

    // 作ったばかりの技は固定ダメージでない(既定 false)
    [Test]
    public void IsFixedDamage_既定はfalse()
    {
        Assert.IsFalse(_f.CreateAbility(Power).IsFixedDamage);
    }

    // 固定でない技は今までどおり防御が効く: 防御0の相手に威力150なら 150 × 256 / 156 = 246.15 → 246
    [Test]
    public void Execute_固定でない技は今までどおり防御が効く()
    {
        _benchmark.Defense = 0f;

        Assert.AreEqual(246, DamageOnce(CreateReference(), _benchmark));
    }

    // 固定でない技は今までどおり気合で軽減される(基準の相手で150 × 0.7 = 105)
    [Test]
    public void Execute_固定でない技は今までどおり気合で軽減される()
    {
        _f.Give(_benchmark, _f.CreateReduction(0.3f, consumedByHit: true));

        Assert.AreEqual(105, DamageOnce(CreateReference(), _benchmark));
    }

    // ---- helpers ----

    // 固定ダメージの技(既定は威力150・単体・無属性・魔法。グラビティと同じ攻撃タイプ)
    AbilityDataAsset CreateFixed(
        int attackCount = 1, AbilityTarget target = AbilityTarget.Single,
        AttributeType attribute = AttributeType.None, AttackType attackType = AttackType.Magic)
    {
        var ability = _f.CreateAbility(Power, attackCount, target, attribute, attackType);
        ability.IsFixedDamage = true;
        return ability;
    }

    // 防御・耐性の高い相手(_tough)の耐性が効く属性(火)・攻撃タイプ(魔法)の固定ダメージの技
    AbilityDataAsset CreateToughFixed(int attackCount = 1) =>
        CreateFixed(attackCount, attribute: AttributeType.Fire, attackType: AttackType.Magic);

    // 比較用の、同じ威力・攻撃回数・属性の固定でない技
    AbilityDataAsset CreateReference(int attackCount = 1) =>
        _f.CreateAbility(Power, attackCount, AbilityTarget.Single, AttributeType.Fire, AttackType.Magic);

    // 被ダメージを upRate だけ増やすデバフ(憑依斬のデバフと同じ型。与ダメージ・耐性は変えない)
    HyoizanDebuffDataAsset CreateDamageTakenUp(float upRate) =>
        _hyoizan.Create("被ダメアップ", 0f, upRate, AttributeType.Water, 0f);

    int DamageOnce(AbilityDataAsset ability, CharacterStatus target) =>
        FormulaBattleFixture.AmountOf(_f.Execute(ability, _user, selectedTarget: target), 0, target);

    static AbilityHitTargetDamage HitOf(AbilityMotionRequest request, int hitIndex, CharacterStatus target) =>
        request.Hits[hitIndex].TargetDamages.Single(d => d.Target == target);

    static int[] Damages(AbilityMotionRequest request, CharacterStatus target) =>
        request.Hits.Select(h => h.TargetDamages.Single(d => d.Target == target).Damage).ToArray();

    T Track<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
