using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

// 加速(AccelerationBuffDataAsset)による攻撃力の倍率が、ダメージの式に入ることの検証。
// 通常の攻撃(Execute)・技自身が付ける加速(TriggeredBuffs)・反撃(ExecuteCounter)・敵AIの予測(PredictDamagePerHit・PredictTotalDamage)・回復(掛けない)を扱う。
// 根拠: チケット#364 実装方針「1. 加速」
// - 攻撃力を 1 + AttackRatePerVoltage(0.03) × ボルテージ 倍にする。ボルテージはダメージを計算するその時点の持ち主の値。Voltageがnullなら倍率は1
// - ダメージの式は Power + (使用者Attack × attackMultiplier - 対象Defense)。回復量の式には掛けない
// - Execute は、アビリティ自身のバフ付与(TriggeredBuffs)の後に使用者の倍率を読み、各ヒットのダメージに使う。反撃・敵AIの予測も同じ倍率を使う
// - IAbilityContext.GetAttackMultiplier(characterId) の既定は1。AbilityContext は StatusEffectManager.GetAttackMultiplier に SpecialParameterManager.GetValue を渡して求める
// 共通の数値: 使用者の攻撃力100・技の威力50・対象の守備力30・耐性なし。
//   倍率なしの1発は 50 + 100 - 30 = 120。ボルテージ10の加速(1.3倍)なら 50 + 130 - 30 = 150
//   (式全体に1.3を掛けた (50+100-30)×1.3 = 156 とは区別できる)
public class AbilityExecutor_Acceleration_Test
{
    const float UserAttack = 100f;
    const float Power = 50f;
    const float TargetDefense = 30f;
    const int BaseDamage = 120;
    const int AcceleratedDamage = 150;

    ReductionBattleFixture _f;
    List<Object> _created;
    SpecialParameterDataAsset _voltage;
    CharacterStatus _user;   // 攻撃する側(味方0)
    CharacterStatus _ally;   // 味方1
    CharacterStatus _target; // 攻撃される側(敵0)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _created = new List<Object>();
        _voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        _voltage.Name = "ボルテージ";
        _voltage.InitialValue = 0;
        _voltage.MaxValue = 10;
        _created.Add(_voltage);
        _user = _f.Players[0];
        _ally = _f.Players[1];
        _target = _f.Enemies[0];
        _user.Attack = UserAttack;
        _target.Defense = TargetDefense;
        _f.SpecialParameterManager.Register(_user.Id, _voltage);
        _f.SpecialParameterManager.Register(_target.Id, _voltage);
        _f.AssertParticipants(_user, _ally, _target);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _f.Dispose();
        _formula?.Dispose();
    }

    AccelerationBuffDataAsset CreateAcceleration(SpecialParameterDataAsset voltage, string name = "加速")
    {
        var asset = ScriptableObject.CreateInstance<AccelerationBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.Voltage = voltage;
        _created.Add(asset);
        return asset;
    }

    void SetVoltage(CharacterStatus character, int value) =>
        _f.SpecialParameterManager.Increment(character.Id, _voltage, value - _f.SpecialParameterManager.GetValue(character.Id, _voltage));

    void GiveAcceleration(CharacterStatus owner) =>
        Assert.IsTrue(_f.Manager.TryApply(owner.Id, CreateAcceleration(_voltage), owner), "前提: 加速が付かなかった");

    AbilityContext CreateContext(CharacterStatus self) =>
        new AbilityContext(self, _f.Characters, _f.Manager, _f.SpecialParameterManager);

    // ==== 新しいダメージの式(チケット#366)の中での加速 ====
    // 根拠: チケット#366 仕様「加速・アドレナリン(ボルテージャーのバフ)との組み合わせ」
    //   加速の倍率 = 1 + 0.03 × 使用者のその時点のボルテージ(Voltageが未設定なら1)。
    //   式では「使用者のAttack / 使用者の素のAttack」にこの倍率を掛ける
    //   反撃では反撃する側の倍率。敵AIの予測にも含める。トラップと回復量には掛けない。
    //   対象に付いた加速は使用者のダメージを変えない。技自身が付ける加速は、その技のダメージから効く
    //   端数は加速を掛けた後も切り捨て(切り捨ての前に0.0001を足す。2026-11-03に偶数丸めから変更)
    // 共通の数値: 素のAttack 80・Defense 100(基準)。Power 50 の1発は 50、ボルテージ10の加速(1.3倍)で 65
    // 下の新しいテストは、上の SetUp が作る旧フィクスチャ(_f)ではなく、FormulaBattleFixture(_formula)で戦闘を組む

    const float FormulaBaseAttack = 80f;
    const float FormulaPower = 50f;

    FormulaBattleFixture _formula;

    // 味方(素のAttack 80)×playerCount・敵(素のAttack 80)×enemyCount の戦闘を組み、全員にボルテージを持たせる
    (CharacterStatus User, CharacterStatus Target) SetupFormula(int playerCount = 1, int enemyCount = 1)
    {
        _formula = FormulaBattleFixture.Create(
            Enumerable.Repeat(FormulaBaseAttack, playerCount).ToArray(),
            Enumerable.Repeat(FormulaBaseAttack, enemyCount).ToArray());
        foreach (var character in _formula.Characters)
        {
            _formula.SpecialParameterManager.Register(character.Id, _voltage);
        }
        return (_formula.Players[0], _formula.Enemies[0]);
    }

    void SetFormulaVoltage(CharacterStatus character, int value)
    {
        var manager = _formula.SpecialParameterManager;
        manager.Increment(character.Id, _voltage, value - manager.GetValue(character.Id, _voltage));
        Assert.AreEqual(value, manager.GetValue(character.Id, _voltage), "前提: ボルテージ");
    }

    void GiveFormulaAcceleration(CharacterStatus owner, SpecialParameterDataAsset voltage = null) =>
        _formula.Give(owner, CreateAcceleration(voltage ?? _voltage));

    int FormulaDamage(AbilityDataAsset ability, CharacterStatus user, CharacterStatus target, int hitIndex = 0) =>
        FormulaBattleFixture.AmountOf(_formula.Execute(ability, user, selectedTarget: target), hitIndex, target);

    // ---- 通常の攻撃(Execute) ----

    // 数値例: Power 50・素のAttackのまま・Defense 100の相手に、ボルテージ10の加速あり → 50 × 1.3 = 65
    [Test]
    public void Execute_新しい式_数値例_ボルテージ10の加速で50が65になる()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, 10);
        GiveFormulaAcceleration(user);

        Assert.AreEqual(65, FormulaDamage(_formula.CreateAbility(FormulaPower), user, target));
    }

    // 加速の倍率はボルテージに比例する(1 + 0.03 × ボルテージ)。Power 50・Defense 100 の1発
    // (ボルテージ → 期待ダメージ。端数は切り捨て)
    [TestCase(0, ExpectedResult = 50, TestName = "Execute_新しい式_ボルテージ0の加速では倍率1で50")]
    [TestCase(1, ExpectedResult = 51, TestName = "Execute_新しい式_ボルテージ1の加速では1点03倍で51点5を切り捨てて51")]
    [TestCase(2, ExpectedResult = 53, TestName = "Execute_新しい式_ボルテージ2の加速では1点06倍で53")]
    [TestCase(4, ExpectedResult = 56, TestName = "Execute_新しい式_ボルテージ4の加速では1点12倍で56")]
    [TestCase(8, ExpectedResult = 62, TestName = "Execute_新しい式_ボルテージ8の加速では1点24倍で62")]
    [TestCase(9, ExpectedResult = 63, TestName = "Execute_新しい式_ボルテージ9の加速では1点27倍で63点5を切り捨てて63")]
    public int Execute_新しい式_加速の倍率はボルテージに比例する(int voltage)
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, voltage);
        GiveFormulaAcceleration(user);

        return FormulaDamage(_formula.CreateAbility(FormulaPower), user, target);
    }

    // 加速の倍率は「Attackの比」に掛け合わされる(足し算ではない):
    // 素のAttack 80 → 今のAttack 96(比1.2)にボルテージ10の加速 → 50 × 1.2 × 1.3 = 78(足し算なら 50 × 1.5 = 75)
    [Test]
    public void Execute_新しい式_加速の倍率はAttackの比に掛け合わされる()
    {
        var (user, target) = SetupFormula();
        user.Attack = 96f;
        SetFormulaVoltage(user, 10);
        GiveFormulaAcceleration(user);

        Assert.AreEqual(78, FormulaDamage(_formula.CreateAbility(FormulaPower), user, target));
    }

    // 加速の倍率は対象のDefenseの倍率とも掛け合わされる: Power 40・Defense 22(防御の倍率1.5)・ボルテージ5(1.15倍)
    // → 40 × 1.15 × 1.5 = 69
    [Test]
    public void Execute_新しい式_加速の倍率はDefenseの倍率と掛け合わされる()
    {
        var (user, target) = SetupFormula();
        target.Defense = 22f;
        SetFormulaVoltage(user, 5);
        GiveFormulaAcceleration(user);

        Assert.AreEqual(69, FormulaDamage(_formula.CreateAbility(40f), user, target));
    }

    // 加速は技のすべての発に掛かる(3発とも 65)
    [Test]
    public void Execute_新しい式_加速は多段技のすべての発に掛かる()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, 10);
        GiveFormulaAcceleration(user);

        var request = _formula.Execute(_formula.CreateAbility(FormulaPower, attackCount: 3), user, selectedTarget: target);

        CollectionAssert.AreEqual(new[] { 65, 65, 65 },
            Enumerable.Range(0, 3).Select(i => FormulaBattleFixture.AmountOf(request, i, target)).ToArray());
    }

    // Voltageが未設定の加速は倍率1(ボルテージが10でも 50 のまま)
    [Test]
    public void Execute_新しい式_Voltageが未設定の加速ではダメージは変わらない()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, 10);
        _formula.Give(user, CreateAcceleration(null));

        Assert.AreEqual(50, FormulaDamage(_formula.CreateAbility(FormulaPower), user, target));
    }

    // ボルテージは加速が付いた時点ではなく、ダメージを計算するその時点の値を読む(付与時2 → 計算時10 なら 65)
    [Test]
    public void Execute_新しい式_ボルテージはダメージを計算する時点の値を読む()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, 2);
        GiveFormulaAcceleration(user);
        SetFormulaVoltage(user, 10);

        Assert.AreEqual(65, FormulaDamage(_formula.CreateAbility(FormulaPower), user, target));
    }

    // 対象に付いた加速は、使用者のダメージを変えない(対象のボルテージ10・加速ありでも 50)
    [Test]
    public void Execute_新しい式_対象に付いた加速は使用者のダメージを変えない()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(target, 10);
        GiveFormulaAcceleration(target);

        Assert.AreEqual(50, FormulaDamage(_formula.CreateAbility(FormulaPower), user, target));
    }

    // 味方に付いた加速は、使用者のダメージを変えない(味方1のボルテージ10・加速ありでも 50)
    [Test]
    public void Execute_新しい式_ほかの味方に付いた加速は使用者のダメージを変えない()
    {
        var (user, target) = SetupFormula(playerCount: 2);
        var ally = _formula.Players[1];
        SetFormulaVoltage(ally, 10);
        GiveFormulaAcceleration(ally);

        Assert.AreEqual(50, FormulaDamage(_formula.CreateAbility(FormulaPower), user, target));
    }

    // 加速を持つキャラのボルテージは、ほかのキャラのボルテージでは決まらない(使用者0・対象10 → 倍率1で 50)
    [Test]
    public void Execute_新しい式_加速の倍率は使用者自身のボルテージで決まる()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, 0);
        SetFormulaVoltage(target, 10);
        GiveFormulaAcceleration(user);

        Assert.AreEqual(50, FormulaDamage(_formula.CreateAbility(FormulaPower), user, target));
    }

    // 技自身が使用者に付ける加速(TriggeredBuffs)は、その技の1発目から効く(ボルテージ10 → 65)
    [Test]
    public void Execute_新しい式_技自身が付ける加速はその技のダメージから効く()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, 10);
        var ability = _formula.CreateAbility(FormulaPower, attackCount: 2);
        ability.TriggeredBuffs = new BuffDataAsset[] { CreateAcceleration(_voltage) };
        ability.TriggeredBuffRecipient = BuffRecipient.Self;

        var request = _formula.Execute(ability, user, selectedTarget: target);

        Assert.AreEqual(65, FormulaBattleFixture.AmountOf(request, 0, target), "1発目");
        Assert.AreEqual(65, FormulaBattleFixture.AmountOf(request, 1, target), "2発目");
    }

    // 回復量には加速を掛けない(回復技Power 60・ボルテージ10の加速ありでも 60 回復)
    [Test]
    public void Execute_新しい式_回復量には加速を掛けない()
    {
        var (user, _) = SetupFormula();
        SetFormulaVoltage(user, 10);
        GiveFormulaAcceleration(user);

        var request = _formula.Execute(_formula.CreateHeal(60f, AbilityTarget.SingleAlly), user, selectedTarget: user);

        Assert.AreEqual(60, FormulaBattleFixture.AmountOf(request, 0, user));
    }

    // ---- 反撃(ExecuteCounter) ----

    // 反撃では反撃する側の加速の倍率を掛ける(反撃する側のボルテージ10 → 40 × 1.3 = 52)
    [Test]
    public void ExecuteCounter_新しい式_反撃する側の加速の倍率を掛ける()
    {
        var (attacker, counterer) = SetupFormula();
        SetFormulaVoltage(counterer, 10);
        GiveFormulaAcceleration(counterer);

        var request = _formula.ExecuteCounter(_formula.CreateAbility(40f), counterer, attacker);

        Assert.AreEqual(52, FormulaBattleFixture.AmountOf(request, 0, attacker));
    }

    // 反撃では、攻撃してきた側(反撃を受ける側)の加速は掛けない(攻撃者のボルテージ10・加速ありでも 40)
    [Test]
    public void ExecuteCounter_新しい式_攻撃者の加速は反撃のダメージを変えない()
    {
        var (attacker, counterer) = SetupFormula();
        SetFormulaVoltage(attacker, 10);
        GiveFormulaAcceleration(attacker);

        var request = _formula.ExecuteCounter(_formula.CreateAbility(40f), counterer, attacker);

        Assert.AreEqual(40, FormulaBattleFixture.AmountOf(request, 0, attacker));
    }

    // ---- トラップ ----

    // トラップには加速を掛けない: トラップを付けたキャラがボルテージ10の加速を持っていても、40 × 0.5 = 20 のまま(掛けると 26)
    [Test]
    public void CreateRequests_新しい式_トラップには付けたキャラの加速を掛けない()
    {
        var (setter, holder) = SetupFormula();
        SetFormulaVoltage(setter, 10);
        GiveFormulaAcceleration(setter);
        _formula.Give(holder, _formula.CreateTrap(40f, 0.5f), setter);

        var request = TrapExecutor.CreateRequests(holder, _formula.Characters, _formula.Manager).Single();

        Assert.AreEqual(20, FormulaBattleFixture.AmountOf(request, 0, holder));
    }

    // ---- 敵AIの予測 ----

    // PredictDamagePerHit は使用者の加速を含める(ボルテージ10 → 65)
    [Test]
    public void PredictDamagePerHit_新しい式_使用者の加速を含める()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, 10);
        GiveFormulaAcceleration(user);

        Assert.AreEqual(65, AbilityExecutor.PredictDamagePerHit(_formula.CreateAbility(FormulaPower), user, target, _formula.CreateContext(user)));
    }

    // PredictTotalDamage も使用者の加速を含める(ボルテージ10・3発 → 65 × 3 = 195)
    [Test]
    public void PredictTotalDamage_新しい式_使用者の加速を含める()
    {
        var (user, target) = SetupFormula();
        SetFormulaVoltage(user, 10);
        GiveFormulaAcceleration(user);

        Assert.AreEqual(195, AbilityExecutor.PredictTotalDamage(_formula.CreateAbility(FormulaPower, attackCount: 3), user, target, _formula.CreateContext(user)));
    }

    // 加速ありの予測は、実際に撃ったときの1発のダメージと一致する(Attack比1.2・Defense 22・ボルテージ7 → 40 × 1.2 × 1.21 × 1.5 = 87.12 を切り捨てて 87)
    [Test]
    public void PredictDamagePerHit_新しい式_加速ありでも実行時の1発のダメージと一致する()
    {
        var (user, target) = SetupFormula();
        user.Attack = 96f;
        target.Defense = 22f;
        SetFormulaVoltage(user, 7);
        GiveFormulaAcceleration(user);
        var ability = _formula.CreateAbility(40f);

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, user, target, _formula.CreateContext(user));
        var actual = FormulaDamage(ability, user, target);

        Assert.AreEqual(87, predicted, "予測");
        Assert.AreEqual(87, actual, "実際");
    }

    // ---- AbilityContext ----

    // AbilityContext.GetAttackMultiplier は、そのキャラの加速とボルテージから倍率を求める(ボルテージ10 → 1.3)
    [Test]
    public void AbilityContext_GetAttackMultiplierは加速とボルテージから求める()
    {
        SetVoltage(_user, 10);
        GiveAcceleration(_user);

        Assert.AreEqual(1.3f, CreateContext(_user).GetAttackMultiplier(_user.Id), 0.00001f);
    }

    // AbilityContext.GetAttackMultiplier は、加速が無ければ1
    [Test]
    public void AbilityContext_GetAttackMultiplierは加速が無ければ1()
    {
        SetVoltage(_user, 10);

        Assert.AreEqual(1f, CreateContext(_user).GetAttackMultiplier(_user.Id));
    }

    // IAbilityContextの既定実装では、攻撃力の倍率は1
    [Test]
    public void IAbilityContextの既定のGetAttackMultiplierは1()
    {
        IAbilityContext context = new DefaultOnlyContext();

        Assert.AreEqual(1f, context.GetAttackMultiplier("any"));
    }

    // 既定実装だけを使う(GetAttackMultiplierを実装しない)文脈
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
