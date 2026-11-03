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

    // ---- 通常の攻撃(Execute) ----

    // 加速が無ければ、従来どおりのダメージ(基準: 120)
    [Test]
    public void Execute_加速が無ければ従来どおりのダメージ()
    {
        SetVoltage(_user, 10);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // ボルテージ10の加速が付いていると、攻撃力だけが1.3倍になる(50 + 100×1.3 - 30 = 150)
    [Test]
    public void Execute_ボルテージ10の加速で攻撃力が1点3倍になる()
    {
        SetVoltage(_user, 10);
        GiveAcceleration(_user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(AcceleratedDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // ボルテージ0なら、加速が付いていても倍率は1(120)
    [Test]
    public void Execute_ボルテージ0なら加速があっても変わらない()
    {
        SetVoltage(_user, 0);
        GiveAcceleration(_user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 加速のVoltageが未設定(null)なら、ボルテージが10でも倍率は1(120)
    [Test]
    public void Execute_Voltageがnullの加速では変わらない()
    {
        SetVoltage(_user, 10);
        Assert.IsTrue(_f.Manager.TryApply(_user.Id, CreateAcceleration(null), _user), "前提: 加速が付かなかった");

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // ボルテージは付与したときではなく、ダメージを計算するその時点の値を使う(付与時0 → 攻撃時10 なら150)
    [Test]
    public void Execute_ボルテージは攻撃する時点の値を使う()
    {
        SetVoltage(_user, 0);
        GiveAcceleration(_user);
        SetVoltage(_user, 10);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(AcceleratedDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // ボルテージは持ち主(使用者)の値を使う。使用者0・対象10なら倍率は1(120)
    [Test]
    public void Execute_ボルテージは使用者自身の値を使う()
    {
        SetVoltage(_user, 0);
        SetVoltage(_target, 10);
        GiveAcceleration(_user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 対象に付いた加速は、使用者の与えるダメージを変えない(120)
    [Test]
    public void Execute_対象に付いた加速は使用者のダメージを変えない()
    {
        SetVoltage(_user, 10);
        SetVoltage(_target, 10);
        GiveAcceleration(_target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 多段の技では、すべてのヒットに同じ倍率が掛かる(3発とも150)
    [Test]
    public void Execute_多段の技ではすべてのヒットに掛かる()
    {
        SetVoltage(_user, 10);
        GiveAcceleration(_user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 3), _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(
            new[] { AcceleratedDamage, AcceleratedDamage, AcceleratedDamage },
            Enumerable.Range(0, 3).Select(i => ReductionBattleFixture.DamageOf(request, i, _target)).ToArray());
    }

    // 技自身が付ける加速(TriggeredBuffs)は、その技のダメージから効く(薙ぎ払い)
    [Test]
    public void Execute_技自身が付ける加速はその技から効く()
    {
        SetVoltage(_user, 10);
        var ability = _f.CreateAbility(AbilityTarget.Single, Power);
        ability.TriggeredBuffs = new BuffDataAsset[] { CreateAcceleration(_voltage) };

        var request = _f.Execute(ability, _user, new AbilityMotionState(), _target);

        Assert.AreEqual(AcceleratedDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 回復量には攻撃力の倍率を掛けない(威力50 + 攻撃力100 = 150のまま。1.3倍なら180)
    [Test]
    public void Execute_回復量には掛けない()
    {
        SetVoltage(_user, 10);
        GiveAcceleration(_user);
        _ally.SetCurrentHp(1);
        var heal = _f.CreateAbility(AbilityTarget.SingleAlly, Power);
        heal.EffectType = AbilityEffectType.Heal;

        var request = _f.Execute(heal, _user, new AbilityMotionState(), _ally);

        Assert.AreEqual(150, ReductionBattleFixture.DamageOf(request, 0, _ally));
    }

    // ---- 反撃(ExecuteCounter) ----

    // 反撃する側に加速が付いていれば、反撃のダメージにもその倍率が掛かる(150)
    [Test]
    public void ExecuteCounter_反撃する側の加速の倍率が掛かる()
    {
        SetVoltage(_user, 10);
        GiveAcceleration(_user);
        var counterAbility = _f.CreateAbility(AbilityTarget.Single, Power);
        var state = new AbilityMotionState();
        AbilityMotionRequest? received = null;
        using var subscription = state.OnMotionRequested.Subscribe(r => received = r);

        AbilityExecutor.ExecuteCounter(
            counterAbility, _user, _target, _f.Characters, _f.Manager, _f.SpecialParameterManager, _f.TurnOrderCalculator, state);

        Assert.IsTrue(received.HasValue, "前提: 反撃の要求が出ている");
        Assert.AreEqual(AcceleratedDamage, ReductionBattleFixture.DamageOf(received.Value, 0, _target));
    }

    // ---- 敵AIの予測 ----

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

    // 1発の予測にも、使用者の加速の倍率を含める(150)
    [Test]
    public void PredictDamagePerHit_使用者の加速の倍率を含める()
    {
        SetVoltage(_user, 10);
        GiveAcceleration(_user);

        var predicted = AbilityExecutor.PredictDamagePerHit(_f.CreateAbility(AbilityTarget.Single, Power), _user, _target, CreateContext(_user));

        Assert.AreEqual(AcceleratedDamage, predicted);
    }

    // 合計の予測にも、すべてのヒットに加速の倍率を含める(3発 × 150 = 450)
    [Test]
    public void PredictTotalDamage_すべてのヒットに加速の倍率を含める()
    {
        SetVoltage(_user, 10);
        GiveAcceleration(_user);

        var predicted = AbilityExecutor.PredictTotalDamage(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 3), _user, _target, CreateContext(_user));

        Assert.AreEqual(AcceleratedDamage * 3, predicted);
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
