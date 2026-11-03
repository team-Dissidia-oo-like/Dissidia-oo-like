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

    // ---- 反撃(ExecuteCounter) ----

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
