using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;
using Object = UnityEngine.Object;

// 被ダメージ軽減(気合・反撃の構え)と聖なる護りのテストが共有する、実際の戦闘と同じ前提の対戦フィクスチャ。
// 根拠: Spec-Documents(ticket/320、PR #73) システム/アビリティ実行.md「被ダメージの軽減」、システム/状態効果/個別効果.md
// 実際のゲームと同じ前提にするため、キャラは BattleSetupData → BattleMemberManager が作った本物の CharacterStatus を使い、
// StatusEffectManager もそのキャラ一覧を持つ本物を使う(Id が空・一覧に居ない・HP0のキャラを使者・対象・付与者にしない)。
// 全員 HP1000(多段・全体攻撃の合計でも倒れない)・攻撃力0・守備力0・耐性なしから始める
public class ReductionBattleFixture : IDisposable
{
    public const int Hp = 1000;

    public StatusEffectManager Manager { get; }
    public TurnManager TurnManager { get; }
    public SpecialParameterManager SpecialParameterManager { get; }
    public TurnOrderCalculator TurnOrderCalculator { get; }
    public IReadOnlyList<CharacterStatus> Characters { get; }
    public List<CharacterStatus> Players { get; }
    public List<CharacterStatus> Enemies { get; }

    readonly List<Object> _created;

    ReductionBattleFixture(
        StatusEffectManager manager, TurnManager turnManager, TurnOrderCalculator turnOrderCalculator,
        IReadOnlyList<CharacterStatus> characters, List<Object> created)
    {
        Manager = manager;
        TurnManager = turnManager;
        TurnOrderCalculator = turnOrderCalculator;
        SpecialParameterManager = new SpecialParameterManager();
        Characters = characters;
        Players = characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        Enemies = characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        _created = created;
    }

    public static ReductionBattleFixture Create(int playerCount, int enemyCount)
    {
        var created = new List<Object>();
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < playerCount; i++)
        {
            var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            asset.Name = $"味方{i}";
            asset.Speed = 10f;
            asset.HP = Hp;
            EnsureId(asset);
            created.Add(asset);
            playerPairs.Add(new PlayerDataPositionPair(asset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            asset.Name = $"敵{i}";
            asset.Speed = 10f;
            asset.HP = Hp;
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

        var fixture = new ReductionBattleFixture(manager, turnManager, turnOrderCalculator, battleMemberManager.Characters, created);
        foreach (var character in fixture.Characters)
        {
            character.SetCurrentHp(Hp);
            character.Attack = 0f;
            character.Defense = 0f;
            character.AttributeResistance = new List<AttributeTypeResistanceEntry>();
            character.AttackTypeResistance = new List<AttackTypeResistanceEntry>();
        }
        Assert.AreEqual(playerCount, fixture.Players.Count, "前提: 味方の人数");
        Assert.AreEqual(enemyCount, fixture.Enemies.Count, "前提: 敵の人数");
        fixture.AssertParticipants(fixture.Characters.ToArray());
        return fixture;
    }

    // 使用者・対象・付与者が、この対戦に実在する(Idがあり、一覧にいて、重複しない)生きたキャラであることを確かめる
    public void AssertParticipants(params CharacterStatus[] participants)
    {
        foreach (var participant in participants)
        {
            Assert.IsNotNull(participant, "前提: 参加者がnull");
            Assert.IsFalse(string.IsNullOrEmpty(participant.Id), $"前提: {participant.Name} のIdが空");
            Assert.IsTrue(Characters.Contains(participant), $"前提: {participant.Name} が対戦のキャラ一覧に居ない");
            Assert.IsTrue(participant.IsAlive, $"前提: {participant.Name} が生きていない(HP0)");
        }
        Assert.AreEqual(Characters.Count, Characters.Select(c => c.Id).Distinct().Count(), "前提: キャラのIdが重複している");
    }

    // ---- 効果アセットの作成 ----

    // 気合: 次の1ヒットを30%軽減し、そのヒットで解除される(持続3ターン)
    public DamageReductionBuffDataAsset CreateFocus(string name = "気合") => CreateReductionBuff(name, 0.3f, true, 3);

    // 反撃の構え: 受けるダメージを常に5%軽減する(解除されない)
    public DamageReductionBuffDataAsset CreateCounterStance(string name = "反撃の構え") => CreateReductionBuff(name, 0.05f, false, 3);

    public DamageReductionBuffDataAsset CreateReductionBuff(string name, float rate, bool consumedByHit, int duration)
    {
        var asset = ScriptableObject.CreateInstance<DamageReductionBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.Rate = rate;
        asset.ConsumedByHit = consumedByHit;
        _created.Add(asset);
        return asset;
    }

    // 聖なる護り: 守備+20・全属性耐性+0.1・新しいデバフを受け付けない(持続2ターン)
    public HolyProtectionBuffDataAsset CreateHolyProtection(string name = "聖なる護り")
    {
        var asset = ScriptableObject.CreateInstance<HolyProtectionBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 2;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        _created.Add(asset);
        return asset;
    }

    public BuffDataAsset CreateBuff(string name, BuffCategory category = BuffCategory.Other, EffectFrame frame = EffectFrame.Silver, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        asset.Category = category;
        _created.Add(asset);
        return asset;
    }

    public DebuffDataAsset CreateDebuff(string name, EffectFrame frame = EffectFrame.None, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    public AttackDownDebuffDataAsset CreateAttackDown(string name, float amount, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<AttackDownDebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.None;
        asset.Amount = amount;
        _created.Add(asset);
        return asset;
    }

    public AbilityDataAsset CreateAbility(
        AbilityTarget target, float power, int attackCount = 1,
        AttributeType attribute = AttributeType.None, AttackType attackType = AttackType.Melee)
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Name = "テスト用アビリティ";
        asset.Power = power;
        asset.AttackCount = attackCount;
        asset.Target = target;
        asset.Attribute = attribute;
        asset.AttackType = attackType;
        _created.Add(asset);
        return asset;
    }

    // 元のアビリティの威力basePower・倍率powerMultiplier・攻撃回数attackCountでダメージが決まるトラップ
    public TrapDebuffDataAsset CreateTrap(
        string name, TrapScope scope, float basePower, float powerMultiplier, int attackCount = 1,
        AttributeType attribute = AttributeType.None, AttackType attackType = AttackType.Magic)
    {
        var baseAbility = ScriptableObject.CreateInstance<AbilityDataAsset>();
        baseAbility.Name = name + "の元のアビリティ";
        baseAbility.Power = basePower;
        baseAbility.AttackCount = attackCount;
        baseAbility.Attribute = attribute;
        baseAbility.AttackType = attackType;
        baseAbility.Target = scope == TrapScope.Self ? AbilityTarget.Single : AbilityTarget.All;
        _created.Add(baseAbility);

        var trap = ScriptableObject.CreateInstance<TrapDebuffDataAsset>();
        trap.Name = name;
        trap.DurationTurns = 3;
        trap.Frame = EffectFrame.None;
        trap.Category = DebuffCategory.Trap;
        trap.BaseAbility = baseAbility;
        trap.PowerMultiplier = powerMultiplier;
        trap.AttackCount = attackCount;
        trap.Scope = scope;
        _created.Add(trap);
        return trap;
    }

    // ---- 操作・確認 ----

    // アビリティを実行して、AbilityMotionStateに渡った要求を返す。ヒットの反映(NotifyHit)は呼び出し側が進める
    public AbilityMotionRequest Execute(
        AbilityDataAsset ability, CharacterStatus user, AbilityMotionState state, CharacterStatus selectedTarget = null)
    {
        AssertParticipants(user);
        if (selectedTarget != null)
        {
            AssertParticipants(selectedTarget);
        }

        AbilityMotionRequest? received = null;
        using var subscription = state.OnMotionRequested.Subscribe(r => received = r);
        AbilityExecutor.Execute(ability, user, Characters, Manager, SpecialParameterManager, TurnOrderCalculator, state, selectedTarget);
        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return received.Value;
    }

    public bool Has(CharacterStatus character, StatusEffectDataAsset asset) =>
        Manager.GetActiveEffects(character.Id).Any(e => e.Asset == asset);

    // damages[hit] = そのヒットの、対象ごとのダメージ(要求に載った値)
    public static int DamageOf(AbilityMotionRequest request, int hitIndex, CharacterStatus target) =>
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
