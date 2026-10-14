using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// AbilityExecutor.PredictDamagePerHit(「倒せる」の判定と実行で共有する1発のダメージ計算、設計判断D-155)が、
// 実際にExecuteしたときに1発ごとに与えるダメージと一致することを検証する。
// 設計書に無い前提: シグネチャは
//   public static int PredictDamagePerHit(AbilityDataAsset ability, CharacterStatus user, CharacterStatus target, IAbilityContext context)
// (威力はability.CalculatePower(context)で求める想定。Executeと同じくAbilityContextを渡す)
public class AbilityExecutor_PredictDamagePerHit_Test
{
    readonly List<Object> _created = new();

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // 威力・攻撃力・防御力・属性耐性・攻撃属性耐性・丸め方の組み合わせで、予測値が実行時の1発のダメージと一致する
    // (power, attack, defense, fireResistance, meleeResistance)
    [TestCase(10f, 0f, 0f, 0f, 0f)]          // 基本: 10
    [TestCase(10f, 5f, 3f, 0f, 0f)]          // 攻撃力加算・防御力減算: 12
    [TestCase(20f, 0f, 0f, 0.5f, 0f)]        // 属性耐性: 10
    [TestCase(20f, 0f, 0f, -0.5f, 0f)]       // 属性弱点: 30
    [TestCase(20f, 0f, 0f, 0f, 0.25f)]       // 攻撃属性耐性: 15
    [TestCase(10.6f, 0f, 0f, 0f, 0f)]        // 丸めで切り上がる: 11
    [TestCase(10.4f, 0f, 0f, 0f, 0f)]        // 丸めで切り捨てられる: 10
    [TestCase(7f, 0f, 0f, 0.5f, 0f)]         // 3.5の丸め(実行時と同じ丸め方になること)
    [TestCase(10f, 0f, 100f, 0f, 0f)]        // 防御力が上回る: 0
    public void PredictDamagePerHit_実行時の1発のダメージと一致する(float power, float attack, float defense, float fireResistance, float meleeResistance)
    {
        var (statusEffectManager, specialParameterManager, user, target, characters) = CreateBattle();
        user.Attack = attack;
        target.Defense = defense;
        target.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = fireResistance } };
        target.AttackTypeResistance = new List<AttackTypeResistanceEntry> { new() { Type = AttackType.Melee, Value = meleeResistance } };
        var ability = CreateAbility(power);
        ability.Attribute = AttributeType.Fire;
        ability.AttackType = AttackType.Melee;

        var context = new AbilityContext(user, characters, statusEffectManager, specialParameterManager);
        var predicted = AbilityExecutor.PredictDamagePerHit(ability, user, target, context);
        var actual = ExecuteOneHitAndMeasureDamage(ability, user, target, characters, statusEffectManager, specialParameterManager);

        Assert.AreEqual(actual, predicted);
    }

    // 威力を使用者の状態から決めるアビリティ(CalculatePowerの上書き)でも、予測値が実行時の1発のダメージと一致する
    [Test]
    public void PredictDamagePerHit_CalculatePowerを上書きしたアビリティでも実行時と一致する()
    {
        var (statusEffectManager, specialParameterManager, user, target, characters) = CreateBattle();
        var ability = ScriptableObject.CreateInstance<FixedPowerAbility>();
        ability.Power = 1f;
        ability.OverriddenPower = 25f;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);

        var context = new AbilityContext(user, characters, statusEffectManager, specialParameterManager);
        var predicted = AbilityExecutor.PredictDamagePerHit(ability, user, target, context);
        var actual = ExecuteOneHitAndMeasureDamage(ability, user, target, characters, statusEffectManager, specialParameterManager);

        Assert.AreEqual(actual, predicted);
    }

    // 予測は対象のHPを変えない(判定のために呼んでも副作用が無い)
    [Test]
    public void PredictDamagePerHit_対象のHPを変えない()
    {
        var (statusEffectManager, specialParameterManager, user, target, characters) = CreateBattle();
        var ability = CreateAbility(10f);

        var context = new AbilityContext(user, characters, statusEffectManager, specialParameterManager);
        AbilityExecutor.PredictDamagePerHit(ability, user, target, context);

        Assert.AreEqual(100, target.CurrentHp.CurrentValue);
    }

    // targetを指定して1回だけExecuteし、1発目のヒットで減ったHPを実際のダメージとして返す
    static int ExecuteOneHitAndMeasureDamage(
        AbilityDataAsset ability,
        CharacterStatus user,
        CharacterStatus target,
        IReadOnlyList<CharacterStatus> characters,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager)
    {
        var before = target.CurrentHp.CurrentValue;
        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, characters, statusEffectManager, specialParameterManager, new TurnOrderCalculator(), abilityMotionState, target);
        abilityMotionState.NotifyHit();
        return before - target.CurrentHp.CurrentValue;
    }

    (StatusEffectManager, SpecialParameterManager, CharacterStatus user, CharacterStatus target, IReadOnlyList<CharacterStatus> characters) CreateBattle()
    {
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Speed = 10f;
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        _created.Add(enemyAsset);
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Speed = 10f;
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();

        // 敵AIの判定を想定し、敵が使用者・プレイヤーが対象
        var user = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);
        var target = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        user.SetCurrentHp(100);
        target.SetCurrentHp(100);

        return (statusEffectManager, specialParameterManager, user, target, battleMemberManager.Characters);
    }

    AbilityDataAsset CreateAbility(float power)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Power = power;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        return ability;
    }

    // OnValidateはCreateInstanceでは自動実行されずIdが空のままになるため、明示的に採番する
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // CalculatePowerでPowerとは別の威力を返すアビリティ
    class FixedPowerAbility : AbilityDataAsset
    {
        public float OverriddenPower;
        public override float CalculatePower(IAbilityContext context) => OverriddenPower;
    }
}
