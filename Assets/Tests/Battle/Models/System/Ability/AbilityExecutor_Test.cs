using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

public class AbilityExecutor_Test
{
    // Single指定の場合、対象選択UI/AIが無いため暫定的に敵側の先頭(0番目)にダメージが入る
    [Test]
    public void Execute_Single_DamagesFirstEnemy()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.Single, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(90, enemies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(100, enemies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // All指定の場合、敵側全員にダメージが入る
    [Test]
    public void Execute_All_DamagesEveryEnemy()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.All, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(90, enemies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(90, enemies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // 1発あたりのダメージ = (Power + 使用者Attack - 対象Defense) を攻撃回数分だけ与える
    [Test]
    public void Execute_MultipliesDamagePerHitByAttackCount()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        user.Attack = 5f;
        var ability = CreateAbility(power: 10f, attackCount: 3, target: AbilityTarget.Single, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 3);

        // 1発 = 10 + 5 - 0 = 15、3発で45
        Assert.AreEqual(55, enemies[0].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // 対象の防御力がPower+攻撃力を上回っても、ダメージは0未満にならない
    [Test]
    public void Execute_ClampsDamageAtZero_WhenDefenseExceedsPower()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        enemies[0].Defense = 100f;
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.Single, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(100, enemies[0].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // 属性耐性・攻撃属性耐性は割合として乗算される
    [Test]
    public void Execute_AppliesResistancesAsMultipliers()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        enemies[0].AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.5f } };
        var ability = CreateAbility(power: 20f, attackCount: 1, target: AbilityTarget.Single, created);
        ability.Attribute = AttributeType.Fire;

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        // 20 × (1 - 0.5) = 10
        Assert.AreEqual(90, enemies[0].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // TriggeredBuffsは使用者自身に、TriggeredDebuffsは対象に付与される
    [Test]
    public void Execute_AppliesTriggeredBuffsToUser_AndTriggeredDebuffsToTarget()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = "加速";
        buff.Frame = EffectFrame.Silver;
        created.Add(buff);
        var debuff = ScriptableObject.CreateInstance<DebuffDataAsset>();
        debuff.Name = "守備力ダウン";
        debuff.Frame = EffectFrame.None;
        created.Add(debuff);
        var ability = CreateAbility(power: 0f, attackCount: 1, target: AbilityTarget.Single, created);
        ability.TriggeredBuffs = new[] { buff };
        ability.TriggeredDebuffs = new[] { debuff };

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);

        Assert.AreEqual(1, statusEffectManager.GetActiveEffects(user.Id).Count);
        Assert.AreEqual(1, statusEffectManager.GetActiveEffects(enemies[0].Id).Count);

        DestroyAll(created);
    }

    // selectedTargetを指定した場合、Singleの対象は先頭候補ではなく指定した対象になる
    [Test]
    public void Execute_Single_WithSelectedTarget_DamagesSelectedEnemy()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.Single, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(
            ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState,
            selectedTarget: enemies[1]);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(100, enemies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(90, enemies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // selectedTargetを指定した場合、SingleAllyの対象は先頭候補ではなく指定した対象になる
    [Test]
    public void Execute_SingleAlly_WithSelectedTarget_AppliesToSelectedAlly()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, allies) =
            CreateAllyContext(allyCount: 2, created);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.SingleAlly, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(
            ability, user, allies, statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState,
            selectedTarget: allies[1]);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(100, allies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(90, allies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // SingleAllyでselectedTarget未指定の場合、暫定的に味方側の先頭(0番目)が対象になる
    [Test]
    public void Execute_SingleAlly_WithoutSelectedTarget_FallsBackToFirstAlly()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, allies) =
            CreateAllyContext(allyCount: 2, created);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.SingleAlly, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, allies, statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(90, allies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(100, allies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // 対象ごとにApplyAdditionalEffectが(使用者ID, 対象ID)付きで呼ばれる
    [Test]
    public void Execute_InvokesApplyAdditionalEffect_ForEachTarget()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        var ability = ScriptableObject.CreateInstance<TrackingAbilityDataAsset>();
        ability.Target = AbilityTarget.All;
        created.Add(ability);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);

        Assert.AreEqual(2, ability.CallCount);
        Assert.IsTrue(ability.CalledWith.Contains((user.Id, enemies[0].Id)));
        Assert.IsTrue(ability.CalledWith.Contains((user.Id, enemies[1].Id)));

        DestroyAll(created);
    }

    // All指定の場合、戦闘不能(HP0)の敵は対象から除外され、生存している敵のみダメージを受ける
    [Test]
    public void Execute_All_ExcludesDeadEnemy()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        enemies[0].SetCurrentHp(0);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.All, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(0, enemies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(90, enemies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // AllAlly指定の場合、戦闘不能(HP0)の味方は対象から除外され、生存している味方のみ効果を受ける
    [Test]
    public void Execute_AllAlly_ExcludesDeadAlly()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, allies) =
            CreateAllyContext(allyCount: 2, created);
        allies[1].SetCurrentHp(0);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.AllAlly, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, allies, statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(90, allies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(0, allies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // Single指定でselectedTarget未指定の場合、戦闘不能(HP0)の敵は候補から除外され、次に生存している敵が対象になる
    [Test]
    public void Execute_Single_WithoutSelectedTarget_SkipsDeadEnemy_TargetsNextAliveEnemy()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        enemies[0].SetCurrentHp(0);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.Single, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(0, enemies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(90, enemies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // SingleAlly指定でselectedTarget未指定の場合、戦闘不能(HP0)の味方は候補から除外され、次に生存している味方が対象になる
    [Test]
    public void Execute_SingleAlly_WithoutSelectedTarget_SkipsDeadAlly_TargetsNextAliveAlly()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, allies) =
            CreateAllyContext(allyCount: 2, created);
        allies[0].SetCurrentHp(0);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.SingleAlly, created);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, allies, statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
        NotifyHits(abilityMotionState, 1);

        Assert.AreEqual(0, allies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(90, allies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // All指定で敵が全員戦闘不能の場合、対象は0件になりApplyAdditionalEffectも呼ばれない
    [Test]
    public void Execute_All_WhenAllEnemiesDead_TargetsNoOne()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        foreach (var enemy in enemies)
        {
            enemy.SetCurrentHp(0);
        }
        var ability = ScriptableObject.CreateInstance<TrackingAbilityDataAsset>();
        ability.Target = AbilityTarget.All;
        created.Add(ability);

        var abilityMotionState = new AbilityMotionState();
        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);

        Assert.AreEqual(0, ability.CallCount);

        DestroyAll(created);
    }

    // Single指定でselectedTarget未指定かつ敵が全員戦闘不能の場合、対象は0件になりNotifyHitを呼んでも例外にならない
    [Test]
    public void Execute_Single_WhenAllEnemiesDead_WithoutSelectedTarget_DoesNotThrowAndTargetsNoOne()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        foreach (var enemy in enemies)
        {
            enemy.SetCurrentHp(0);
        }
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.Single, created);

        var abilityMotionState = new AbilityMotionState();
        Assert.DoesNotThrow(() =>
        {
            AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);
            NotifyHits(abilityMotionState, 1);
        });

        Assert.AreEqual(0, enemies[0].CurrentHp.CurrentValue);
        Assert.AreEqual(0, enemies[1].CurrentHp.CurrentValue);

        DestroyAll(created);
    }

    // AbilityDataAsset.Attribute/AttackTypeは、AbilityMotionRequestへそのまま引き継がれる
    // (HpStopperManagerが解除条件判定に使うため、ヒットごとの威力等とは別に必須の情報)
    [Test]
    public void Execute_AbilityのAttributeとAttackTypeがAbilityMotionRequestへそのまま渡される()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.Single, created);
        ability.Attribute = AttributeType.Thunder;
        ability.AttackType = AttackType.Ranged;

        var abilityMotionState = new AbilityMotionState();
        AbilityMotionRequest? received = null;
        using var subscription = abilityMotionState.OnMotionRequested.Subscribe(r => received = r);

        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);

        Assert.IsTrue(received.HasValue);
        Assert.AreEqual(AttributeType.Thunder, received.Value.Attribute);
        Assert.AreEqual(AttackType.Ranged, received.Value.AttackType);

        DestroyAll(created);
    }

    // 通常のAbilityDataAssetでは、AbilityMotionRequestのステート名はアセットのMotionStateNameがそのまま使われる
    [Test]
    public void Execute_通常のアビリティはMotionStateNameがそのままAbilityMotionRequestへ渡される()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateAbility(power: 10f, attackCount: 1, target: AbilityTarget.Single, created);
        ability.MotionStateName = "Slash";

        var received = ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreEqual("Slash", received.MotionStateName);

        DestroyAll(created);
    }

    // 必要なバフを付与するアビリティを、そのバフが無い状態で使った場合、ヒット数は土台の攻撃回数になる(自身の付与で判定が変わらない)
    [Test]
    public void Execute_自身が付与するバフが無い状態で使うとヒット数は土台の攻撃回数になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateSelfBuffingConditionalAbility(created);

        var received = ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreEqual(3, received.Hits.Count);

        DestroyAll(created);
    }

    // 必要なバフを付与するアビリティを、そのバフが無い状態で使った場合、ステート名は土台のMotionStateNameになる(自身の付与で判定が変わらない)
    [Test]
    public void Execute_自身が付与するバフが無い状態で使うとステート名は土台のMotionStateNameになる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateSelfBuffingConditionalAbility(created);

        var received = ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreEqual("ShippuGiri", received.MotionStateName);

        DestroyAll(created);
    }

    // バフが無い状態で使っても、アビリティ自身のTriggeredBuffsは判定の後に使用者へ付与される
    [Test]
    public void Execute_自身が付与するバフが無い状態で使っても使用後はそのバフが使用者に付与されている()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateSelfBuffingConditionalAbility(created);
        var requiredBuff = ability.TriggeredBuffs[0];

        ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.IsTrue(statusEffectManager.GetBuffState(user.Id).HasBuff(requiredBuff.Id));

        DestroyAll(created);
    }

    // 必要なバフを既にまとった状態で使った場合、ヒット数は組の攻撃回数になる
    [Test]
    public void Execute_必要なバフをまとった状態で使うとヒット数は組の攻撃回数になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateSelfBuffingConditionalAbility(created);
        statusEffectManager.TryApply(user.Id, ability.TriggeredBuffs[0]);

        var received = ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreEqual(4, received.Hits.Count);

        DestroyAll(created);
    }

    // 必要なバフを既にまとった状態で使った場合、ステート名は組のステート名になる
    [Test]
    public void Execute_必要なバフをまとった状態で使うとステート名は組のステート名になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateSelfBuffingConditionalAbility(created);
        statusEffectManager.TryApply(user.Id, ability.TriggeredBuffs[0]);

        var received = ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreEqual("ShippuGiri_Seiryu", received.MotionStateName);

        DestroyAll(created);
    }

    // バフの無い状態から続けて2回使うと、1回目で付与されたバフにより2回目からヒット数が組の攻撃回数になる
    [Test]
    public void Execute_同じアビリティを2回使うと2回目からヒット数が組の攻撃回数になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateSelfBuffingConditionalAbility(created);

        ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);
        var second = ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreEqual(4, second.Hits.Count);

        DestroyAll(created);
    }

    // バフの無い状態から続けて2回使うと、2回目からステート名が組のステート名になる
    [Test]
    public void Execute_同じアビリティを2回使うと2回目からステート名が組のステート名になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 1, created);
        var ability = CreateSelfBuffingConditionalAbility(created);

        ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);
        var second = ExecuteAndCaptureRequest(ability, user, enemies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreEqual("ShippuGiri_Seiryu", second.MotionStateName);

        DestroyAll(created);
    }

    // 疾風斬り相当: 土台3ヒット/ステートShippuGiri、自身に付与するバフ(青龍の加護相当)をまとっていれば4ヒット/ShippuGiri_Seiryu
    static BuffConditionalAbilityDataAsset CreateSelfBuffingConditionalAbility(List<Object> created)
    {
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = "青龍の加護";
        buff.Frame = EffectFrame.Silver;
        // OnValidateはCreateInstanceでは自動実行されずIdが空のままになるため、明示的に採番する
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(buff, null);
        created.Add(buff);

        var ability = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ability.Power = 10f;
        ability.AttackCount = 3;
        ability.Target = AbilityTarget.Single;
        ability.MotionStateName = "ShippuGiri";
        ability.TriggeredBuffs = new[] { buff };
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>
        {
            new BuffConditionalAbilityDataAsset.BuffCondition
            {
                RequiredBuff = buff,
                AttackCount = 4,
                MotionStateName = "ShippuGiri_Seiryu",
            },
        };
        created.Add(ability);
        return ability;
    }

    static AbilityMotionRequest ExecuteAndCaptureRequest(
        AbilityDataAsset ability,
        CharacterStatus user,
        List<CharacterStatus> enemies,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager,
        TurnOrderCalculator turnOrderCalculator)
    {
        var abilityMotionState = new AbilityMotionState();
        AbilityMotionRequest? received = null;
        using var subscription = abilityMotionState.OnMotionRequested.Subscribe(r => received = r);

        AbilityExecutor.Execute(ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState);

        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return received.Value;
    }

    static (StatusEffectManager, SpecialParameterManager, TurnOrderCalculator, CharacterStatus user, List<CharacterStatus> enemies) CreateContext(int enemyCount, List<Object> created)
    {
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Speed = 10f;
        EnsureId(playerAsset);
        created.Add(playerAsset);
        var enemyAssets = new List<EnemyDataAsset>();
        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Speed = 10f;
            enemyAsset.HP = 100;
            EnsureId(enemyAsset);
            created.Add(enemyAsset);
            enemyAssets.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            enemyPairs);

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();

        var user = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        foreach (var enemy in enemies)
        {
            enemy.SetCurrentHp(100);
        }

        return (statusEffectManager, specialParameterManager, new TurnOrderCalculator(), user, enemies);
    }

    // SingleAllyの対象選択を検証するため、味方(プレイヤー)側だけを複数人用意するコンテキスト
    static (StatusEffectManager, SpecialParameterManager, TurnOrderCalculator, CharacterStatus user, List<CharacterStatus> allies) CreateAllyContext(int allyCount, List<Object> created)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < allyCount; i++)
        {
            var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            playerAsset.Speed = 10f;
            playerAsset.HP = 100;
            EnsureId(playerAsset);
            created.Add(playerAsset);
            playerPairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, new List<EnemyDataPositionPair>());

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();

        var allies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        foreach (var ally in allies)
        {
            ally.SetCurrentHp(100);
        }
        var user = allies[0];

        return (statusEffectManager, specialParameterManager, new TurnOrderCalculator(), user, allies);
    }

    static IReadOnlyList<CharacterStatus> AllCharacters(CharacterStatus user, List<CharacterStatus> enemies)
    {
        var all = new List<CharacterStatus> { user };
        all.AddRange(enemies);
        return all;
    }

    static AbilityDataAsset CreateAbility(float power, int attackCount, AbilityTarget target, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Power = power;
        asset.AttackCount = attackCount;
        asset.Target = target;
        created.Add(asset);
        return asset;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとDictionaryのキーに使えない(nullになる)ため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // ダメージのHP反映はNotifyHit呼び出し時まで遅延されるため、attackCount回分呼んで反映させる
    static void NotifyHits(AbilityMotionState abilityMotionState, int count)
    {
        for (var i = 0; i < count; i++)
        {
            abilityMotionState.NotifyHit();
        }
    }

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // ApplyAdditionalEffectの呼び出し回数と引数を記録するテスト用アビリティ
    class TrackingAbilityDataAsset : AbilityDataAsset
    {
        public int CallCount { get; private set; }
        public List<(string userId, string targetId)> CalledWith { get; } = new();

        public override void ApplyAdditionalEffect(
            string userId,
            string targetId,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters)
        {
            CallCount++;
            CalledWith.Add((userId, targetId));
        }
    }
}
