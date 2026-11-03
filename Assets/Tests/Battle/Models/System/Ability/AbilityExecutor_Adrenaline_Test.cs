using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// アドレナリン(AdrenalineBuffDataAsset)が、新しいダメージの式の中でどう効くかの検証。
// 根拠: チケット#366「ダメージ・回復量の計算式の変更」仕様「加速・アドレナリン(ボルテージャーのバフ)との組み合わせ」
//   アドレナリン: 技の何発目か(0始まりのhitIndex)に応じて、使用者が与えるダメージに掛ける倍率。
//   倍率 = 1 + DamageRatePerHit(既定0.05) × hitIndex。被ダメージ軽減・与ダメージ倍率と同じように掛け合わせる
//   回復量には掛けない。全体攻撃ではどの対象にもその発の倍率を掛ける。対象に付いたアドレナリンは使用者のダメージを変えない。
//   技自身が付けるアドレナリンは、その技から効く。敵AIの予測には含めない(現状の実装)
//   丸め: 加速・アドレナリンを掛けた後も、端数は切り捨て(切り捨ての前に0.0001を足す。2026-11-03に偶数丸めから変更)
// 期待値はすべて仕様の式から手で計算した値。基本は Power 60(各発 60, 63, 66, 69 と割り切れる)で、
// 切り捨てを確かめるテストでは端数の出る値を使う。
// 共通の数値: 素のAttack 80・Defense 100(基準)・耐性なし
public class AbilityExecutor_Adrenaline_Test
{
    const float BaseAttack = 80f;
    const float Power = 60f;

    FormulaBattleFixture _f;
    List<Object> _created;

    [SetUp]
    public void SetUp() => _created = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _f?.Dispose();
    }

    // 使用者=味方0、対象=敵0。全員の素のAttackは80
    (CharacterStatus User, CharacterStatus Target) Setup(int playerCount = 1, int enemyCount = 1)
    {
        _f = FormulaBattleFixture.Create(
            Enumerable.Repeat(BaseAttack, playerCount).ToArray(),
            Enumerable.Repeat(BaseAttack, enemyCount).ToArray());
        return (_f.Players[0], _f.Enemies[0]);
    }

    AdrenalineBuffDataAsset CreateAdrenaline(float damageRatePerHit = 0.05f)
    {
        var asset = ScriptableObject.CreateInstance<AdrenalineBuffDataAsset>();
        asset.Name = "アドレナリン";
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.DamageRatePerHit = damageRatePerHit;
        _created.Add(asset);
        return asset;
    }

    // 各発の、その対象へのダメージ
    static int[] DamagesOf(AbilityMotionRequest request, CharacterStatus target) =>
        Enumerable.Range(0, request.Hits.Count).Select(i => FormulaBattleFixture.AmountOf(request, i, target)).ToArray();

    int[] ExecuteDamages(AbilityDataAsset ability, CharacterStatus user, CharacterStatus target) =>
        DamagesOf(_f.Execute(ability, user, selectedTarget: target), target);

    // ---- 1発ごとの倍率 ----

    // 1発目は1倍、以降1発ごとに +5%: Power 60 の4発 → 60, 63, 66, 69
    [Test]
    public void Execute_アドレナリンは発ごとに5パーセントずつダメージを上げる()
    {
        var (user, target) = Setup();
        _f.Give(user, CreateAdrenaline());

        CollectionAssert.AreEqual(new[] { 60, 63, 66, 69 }, ExecuteDamages(_f.CreateAbility(Power, attackCount: 4), user, target));
    }

    // 仕様の数値例: Power 50 の3発 → 50, 52.5→52(切り捨て), 55
    [Test]
    public void Execute_数値例_Power50の3発は50と52と55()
    {
        var (user, target) = Setup();
        _f.Give(user, CreateAdrenaline());

        CollectionAssert.AreEqual(new[] { 50, 52, 55 }, ExecuteDamages(_f.CreateAbility(50f, attackCount: 3), user, target));
    }

    // アドレナリンが無ければ、多段技の各発は同じダメージ(60, 60, 60)
    [Test]
    public void Execute_アドレナリンが無ければ各発のダメージは同じ()
    {
        var (user, target) = Setup();

        CollectionAssert.AreEqual(new[] { 60, 60, 60 }, ExecuteDamages(_f.CreateAbility(Power, attackCount: 3), user, target));
    }

    // 1発だけの技では、アドレナリンがあってもダメージは変わらない(hitIndex 0 は1倍で 60)
    [Test]
    public void Execute_1発だけの技ではアドレナリンがあってもダメージは変わらない()
    {
        var (user, target) = Setup();
        _f.Give(user, CreateAdrenaline());

        CollectionAssert.AreEqual(new[] { 60 }, ExecuteDamages(_f.CreateAbility(Power), user, target));
    }

    // 1発ごとの上昇率は DamageRatePerHit で決まる(0.1 なら 60, 66, 72)
    [Test]
    public void Execute_1発ごとの上昇率はDamageRatePerHitで決まる()
    {
        var (user, target) = Setup();
        _f.Give(user, CreateAdrenaline(0.1f));

        CollectionAssert.AreEqual(new[] { 60, 66, 72 }, ExecuteDamages(_f.CreateAbility(Power, attackCount: 3), user, target));
    }

    // ---- 式のほかの因子との掛け合わせ ----

    // Attackの比(96/80 = 1.2)とDefenseの倍率(Defense 22 → 1.5)と掛け合わされる:
    // Power 40 の3発 → 40 × 1.2 × 1.5 = 72 に 1, 1.05, 1.10 を掛けて 72, 75.6→75, 79.2→79(切り捨て)
    [Test]
    public void Execute_アドレナリンはAttackの比とDefenseの倍率に掛け合わされる()
    {
        var (user, target) = Setup();
        user.Attack = 96f;
        target.Defense = 22f;
        _f.Give(user, CreateAdrenaline());

        CollectionAssert.AreEqual(new[] { 72, 75, 79 }, ExecuteDamages(_f.CreateAbility(40f, attackCount: 3), user, target));
    }

    // 使用者の与ダメージ倍率と掛け合わされる: 与ダメージ20%ダウン(0.8倍)で Power 50 の3発 → 40, 42, 44
    [Test]
    public void Execute_アドレナリンは使用者の与ダメージ倍率と掛け合わされる()
    {
        var (user, target) = Setup();
        _f.Give(user, CreateAdrenaline());
        _f.Give(user, _f.CreateDamageDealtDown(0.2f));

        CollectionAssert.AreEqual(new[] { 40, 42, 44 }, ExecuteDamages(_f.CreateAbility(50f, attackCount: 3), user, target));
    }

    // 対象の被ダメージ軽減と掛け合わされる: 解除されない20%軽減(0.8倍)で Power 60 の3発 → 48, 50.4→50, 52.8→52(切り捨て)
    [Test]
    public void Execute_アドレナリンは対象の被ダメージ軽減と掛け合わされる()
    {
        var (user, target) = Setup();
        _f.Give(user, CreateAdrenaline());
        _f.Give(target, _f.CreateReduction(0.2f, consumedByHit: false));

        CollectionAssert.AreEqual(new[] { 48, 50, 52 }, ExecuteDamages(_f.CreateAbility(Power, attackCount: 3), user, target));
    }

    // 加速(攻撃力の倍率)とも掛け合わされる: ボルテージ4の加速(1.12倍)で Power 50 の3発 → 56, 58.8→58, 61.6→61(切り捨て)
    [Test]
    public void Execute_アドレナリンは加速と掛け合わされる()
    {
        var (user, target) = Setup();
        var voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        voltage.Name = "ボルテージ";
        voltage.InitialValue = 0;
        voltage.MaxValue = 10;
        _created.Add(voltage);
        _f.SpecialParameterManager.Register(user.Id, voltage);
        _f.SpecialParameterManager.Increment(user.Id, voltage, 4);
        var acceleration = ScriptableObject.CreateInstance<AccelerationBuffDataAsset>();
        acceleration.Name = "加速";
        acceleration.DurationTurns = 3;
        acceleration.Frame = EffectFrame.Silver;
        acceleration.Category = BuffCategory.Other;
        acceleration.Voltage = voltage;
        _created.Add(acceleration);
        _f.Give(user, acceleration);
        _f.Give(user, CreateAdrenaline());

        CollectionAssert.AreEqual(new[] { 56, 58, 61 }, ExecuteDamages(_f.CreateAbility(50f, attackCount: 3), user, target));
    }

    // ---- 全体攻撃 ----

    // 全体攻撃では、どの対象にもその発の倍率を掛ける(敵2体とも、Power 60 の3発 → 60, 63, 66)
    [Test]
    public void Execute_全体攻撃ではどの対象にもその発の倍率を掛ける()
    {
        var (user, _) = Setup(enemyCount: 2);
        _f.Give(user, CreateAdrenaline());

        var request = _f.Execute(_f.CreateAbility(Power, attackCount: 3, target: AbilityTarget.All), user);

        CollectionAssert.AreEqual(new[] { 60, 63, 66 }, DamagesOf(request, _f.Enemies[0]), "敵0");
        CollectionAssert.AreEqual(new[] { 60, 63, 66 }, DamagesOf(request, _f.Enemies[1]), "敵1");
    }

    // ---- 誰に付いたアドレナリンか ----

    // 対象に付いたアドレナリンは、使用者のダメージを変えない(60, 60, 60)
    [Test]
    public void Execute_対象に付いたアドレナリンは使用者のダメージを変えない()
    {
        var (user, target) = Setup();
        _f.Give(target, CreateAdrenaline());

        CollectionAssert.AreEqual(new[] { 60, 60, 60 }, ExecuteDamages(_f.CreateAbility(Power, attackCount: 3), user, target));
    }

    // ほかの味方に付いたアドレナリンは、使用者のダメージを変えない(60, 60, 60)
    [Test]
    public void Execute_ほかの味方に付いたアドレナリンは使用者のダメージを変えない()
    {
        var (user, target) = Setup(playerCount: 2);
        _f.Give(_f.Players[1], CreateAdrenaline());

        CollectionAssert.AreEqual(new[] { 60, 60, 60 }, ExecuteDamages(_f.CreateAbility(Power, attackCount: 3), user, target));
    }

    // 技自身が使用者に付けるアドレナリン(TriggeredBuffs)は、その技から効く(60, 63, 66)
    [Test]
    public void Execute_技自身が付けるアドレナリンはその技から効く()
    {
        var (user, target) = Setup();
        var ability = _f.CreateAbility(Power, attackCount: 3);
        ability.TriggeredBuffs = new BuffDataAsset[] { CreateAdrenaline() };
        ability.TriggeredBuffRecipient = BuffRecipient.Self;

        CollectionAssert.AreEqual(new[] { 60, 63, 66 }, ExecuteDamages(ability, user, target));
    }

    // ---- 回復 ----

    // 回復量にはアドレナリンを掛けない(回復技Power 60 の3発 → 60, 60, 60)
    [Test]
    public void Execute_回復量にはアドレナリンを掛けない()
    {
        var (user, _) = Setup();
        _f.Give(user, CreateAdrenaline());
        var heal = _f.CreateAbility(Power, attackCount: 3, target: AbilityTarget.SingleAlly,
            attackType: AttackType.Magic, effectType: AbilityEffectType.Heal);

        CollectionAssert.AreEqual(new[] { 60, 60, 60 }, DamagesOf(_f.Execute(heal, user, selectedTarget: user), user));
    }

    // ---- 敵AIの予測(現状は含めない) ----

    // PredictDamagePerHit はアドレナリンを含めない(1発の予測は 60)
    [Test]
    public void PredictDamagePerHit_アドレナリンを含めない()
    {
        var (user, target) = Setup();
        _f.Give(user, CreateAdrenaline());

        Assert.AreEqual(60, AbilityExecutor.PredictDamagePerHit(_f.CreateAbility(Power, attackCount: 3), user, target, _f.CreateContext(user)));
    }

    // PredictTotalDamage はアドレナリンを含めない(3発の予測は 60 × 3 = 180。含めると 60 + 63 + 66 = 189)
    [Test]
    public void PredictTotalDamage_アドレナリンを含めない()
    {
        var (user, target) = Setup();
        _f.Give(user, CreateAdrenaline());

        Assert.AreEqual(180, AbilityExecutor.PredictTotalDamage(_f.CreateAbility(Power, attackCount: 3), user, target, _f.CreateContext(user)));
    }
}
