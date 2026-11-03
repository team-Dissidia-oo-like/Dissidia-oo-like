using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;
using Object = UnityEngine.Object;

// ダメージ・回復量の計算式(チケット#366)のテストが共有する、実際の戦闘と同じ前提の対戦フィクスチャ。
// 根拠: Notionチケット#366「ダメージ・回復量の計算式の変更」の仕様節
//   ダメージ = max(0, Power × (使用者のAttack / 使用者の素のAttack) × (256 − 対象のDefense) / (256 − 100)
//                  × (1 − 属性耐性) × (1 − 攻撃属性耐性) × 被ダメージ軽減の倍率 × 与ダメージ倍率) × クリティカル倍率
//   回復量 = max(0, Power × (使用者のAttack / 使用者の素のAttack))
// 「素のAttack」はキャラクターデータから引き継いだ戦闘開始時のAttackなので、キャラはデータアセット(PlayerDataAsset/EnemyDataAsset)の
// Attackに素の値を入れ、BattleSetupData → BattleMemberManager に本物の CharacterStatus を作らせる。
// バフ・デバフで変わった後のAttackは、作った後に CharacterStatus.Attack を書き換えて表す。
// 全員 HP1000・Defense 100(基準)・耐性なしから始める
public class FormulaBattleFixture : IDisposable
{
    public const int Hp = 1000;
    public const float BenchmarkDefense = 100f;

    public StatusEffectManager Manager { get; }
    public SpecialParameterManager SpecialParameterManager { get; } = new SpecialParameterManager();
    public TurnOrderCalculator TurnOrderCalculator { get; }
    public IReadOnlyList<CharacterStatus> Characters { get; }
    public List<CharacterStatus> Players { get; }
    public List<CharacterStatus> Enemies { get; }

    readonly List<Object> _created;

    FormulaBattleFixture(StatusEffectManager manager, TurnOrderCalculator turnOrderCalculator, IReadOnlyList<CharacterStatus> characters, List<Object> created)
    {
        Manager = manager;
        TurnOrderCalculator = turnOrderCalculator;
        Characters = characters;
        Players = characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        Enemies = characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        _created = created;
    }

    // playerBaseAttacks / enemyBaseAttacks: 各キャラのデータアセットに入れる素のAttack(配列の長さが人数)
    public static FormulaBattleFixture Create(float[] playerBaseAttacks, float[] enemyBaseAttacks)
    {
        var created = new List<Object>();
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < playerBaseAttacks.Length; i++)
        {
            var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            asset.Name = $"味方{i}";
            asset.Speed = 10f;
            asset.HP = Hp;
            asset.Attack = playerBaseAttacks[i];
            asset.Defense = BenchmarkDefense;
            EnsureId(asset);
            created.Add(asset);
            playerPairs.Add(new PlayerDataPositionPair(asset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyBaseAttacks.Length; i++)
        {
            var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            asset.Name = $"敵{i}";
            asset.Speed = 10f;
            asset.HP = Hp;
            asset.Attack = enemyBaseAttacks[i];
            asset.Defense = BenchmarkDefense;
            EnsureId(asset);
            created.Add(asset);
            enemyPairs.Add(new EnemyDataPositionPair(asset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, turnOrderCalculator);
        var manager = new StatusEffectManager(turnManager, battleMemberManager);

        var fixture = new FormulaBattleFixture(manager, turnOrderCalculator, battleMemberManager.Characters, created);
        foreach (var character in fixture.Characters)
        {
            character.SetCurrentHp(Hp);
            character.Defense = BenchmarkDefense;
            character.AttributeResistance = new List<AttributeTypeResistanceEntry>();
            character.AttackTypeResistance = new List<AttackTypeResistanceEntry>();
        }
        Assert.AreEqual(playerBaseAttacks.Length, fixture.Players.Count, "前提: 味方の人数");
        Assert.AreEqual(enemyBaseAttacks.Length, fixture.Enemies.Count, "前提: 敵の人数");
        for (var i = 0; i < playerBaseAttacks.Length; i++)
        {
            Assert.AreEqual(playerBaseAttacks[i], fixture.Players[i].BaseAttack, $"前提: 味方{i}の素のAttack");
        }
        for (var i = 0; i < enemyBaseAttacks.Length; i++)
        {
            Assert.AreEqual(enemyBaseAttacks[i], fixture.Enemies[i].BaseAttack, $"前提: 敵{i}の素のAttack");
        }
        Assert.AreEqual(fixture.Characters.Count, fixture.Characters.Select(c => c.Id).Distinct().Count(), "前提: キャラのIdが重複している");
        return fixture;
    }

    // ---- アセットの作成 ----

    public AbilityDataAsset CreateAbility(
        float power, int attackCount = 1, AbilityTarget target = AbilityTarget.Single,
        AttributeType attribute = AttributeType.None, AttackType attackType = AttackType.Melee,
        AbilityEffectType effectType = AbilityEffectType.Damage)
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Name = "テスト用アビリティ";
        asset.Power = power;
        asset.AttackCount = attackCount;
        asset.Target = target;
        asset.Attribute = attribute;
        asset.AttackType = attackType;
        asset.EffectType = effectType;
        _created.Add(asset);
        return asset;
    }

    public AbilityDataAsset CreateHeal(float power, AbilityTarget target = AbilityTarget.AllAlly, AttributeType attribute = AttributeType.None) =>
        CreateAbility(power, 1, target, attribute, AttackType.Magic, AbilityEffectType.Heal);

    // 被ダメージ軽減(気合: 次の1ヒットを rate 軽減し、そのヒットで解除される)
    public DamageReductionBuffDataAsset CreateReduction(float rate, bool consumedByHit = true)
    {
        var asset = ScriptableObject.CreateInstance<DamageReductionBuffDataAsset>();
        asset.Name = "気合";
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.Rate = rate;
        asset.ConsumedByHit = consumedByHit;
        _created.Add(asset);
        return asset;
    }

    // 与ダメージを dealtDownRate だけ下げるデバフ(濡鳥の怨念と同じ型。属性耐性ダウンは使わない属性に向ける)
    public HyoizanDebuffDataAsset CreateDamageDealtDown(float dealtDownRate)
    {
        var asset = ScriptableObject.CreateInstance<HyoizanDebuffDataAsset>();
        asset.Name = "与ダメージダウン";
        asset.DurationTurns = 4;
        asset.Frame = EffectFrame.Silver;
        asset.DamageDealtDownRate = dealtDownRate;
        asset.DamageTakenUpRate = 0f;
        asset.ResistanceDownAttribute = AttributeType.Water;
        asset.ResistanceDownAmount = 0f;
        _created.Add(asset);
        return asset;
    }

    public CriticalRateBuffDataAsset CreateCriticalRate(float rate)
    {
        var asset = ScriptableObject.CreateInstance<CriticalRateBuffDataAsset>();
        asset.Name = "クリティカル率アップ";
        asset.DurationTurns = 5;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.Rate = rate;
        asset.OnlyWhenTargetHasNoBuffs = false;
        _created.Add(asset);
        return asset;
    }

    public NextAbilityBuffDataAsset CreateNextAbility(float damageMultiplier)
    {
        var asset = ScriptableObject.CreateInstance<NextAbilityBuffDataAsset>();
        asset.Name = "大地の魔力";
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.DamageMultiplier = damageMultiplier;
        asset.SkipUseCost = false;
        _created.Add(asset);
        return asset;
    }

    public AttackDownDebuffDataAsset CreateAttackDown(float amount)
    {
        var asset = ScriptableObject.CreateInstance<AttackDownDebuffDataAsset>();
        asset.Name = "攻撃力ダウン";
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.None;
        asset.Amount = amount;
        _created.Add(asset);
        return asset;
    }

    // 元のアビリティの威力basePower・倍率powerMultiplierでダメージが決まる、付いたキャラ自身に当たるトラップ
    public TrapDebuffDataAsset CreateTrap(float basePower, float powerMultiplier)
    {
        var baseAbility = CreateAbility(basePower, 1, AbilityTarget.Single, AttributeType.None, AttackType.Magic);
        var trap = ScriptableObject.CreateInstance<TrapDebuffDataAsset>();
        trap.Name = "トラップ";
        trap.DurationTurns = 3;
        trap.Frame = EffectFrame.None;
        trap.Category = DebuffCategory.Trap;
        trap.BaseAbility = baseAbility;
        trap.PowerMultiplier = powerMultiplier;
        trap.AttackCount = 1;
        trap.Scope = TrapScope.Self;
        _created.Add(trap);
        return trap;
    }

    // ---- 操作・確認 ----

    public void Give(CharacterStatus holder, StatusEffectDataAsset effect, CharacterStatus source = null) =>
        Assert.IsTrue(Manager.TryApply(holder.Id, effect, source ?? holder), $"前提: {holder.Name} に {effect.Name} が付かなかった");

    // アビリティを実行して、AbilityMotionStateに渡った要求を返す。ヒットの反映(NotifyHit)は呼び出し側が進める
    public AbilityMotionRequest Execute(
        AbilityDataAsset ability, CharacterStatus user, AbilityMotionState state = null, CharacterStatus selectedTarget = null,
        IRandomSource random = null, AbilityUseManager abilityUseManager = null)
    {
        state ??= new AbilityMotionState();
        AbilityMotionRequest? received = null;
        using var subscription = state.OnMotionRequested.Subscribe(r => received = r);
        AbilityExecutor.Execute(ability, user, Characters, Manager, SpecialParameterManager, TurnOrderCalculator, state, selectedTarget, random, abilityUseManager);
        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return received.Value;
    }

    public AbilityMotionRequest ExecuteCounter(AbilityDataAsset counterAbility, CharacterStatus counterer, CharacterStatus attacker)
    {
        var state = new AbilityMotionState();
        AbilityMotionRequest? received = null;
        using var subscription = state.OnMotionRequested.Subscribe(r => received = r);
        AbilityExecutor.ExecuteCounter(counterAbility, counterer, attacker, Characters, Manager, SpecialParameterManager, TurnOrderCalculator, state);
        Assert.IsTrue(received.HasValue, "ExecuteCounterでRequestMotionが呼ばれていない");
        return received.Value;
    }

    public AbilityContext CreateContext(CharacterStatus self) => new AbilityContext(self, Characters, Manager, SpecialParameterManager);

    // そのヒットの、その対象ぶんの値(ダメージまたは回復量)
    public static int AmountOf(AbilityMotionRequest request, int hitIndex, CharacterStatus target) =>
        request.Hits[hitIndex].TargetDamages.Single(d => d.Target == target).Damage;

    public void Dispose()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
