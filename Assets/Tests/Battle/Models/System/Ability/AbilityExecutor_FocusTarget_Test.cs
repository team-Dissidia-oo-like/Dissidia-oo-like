using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// AbilityExecutorがAbilityMotionRequestに入れる「狙う相手」(FocusTarget)の検証。
// 仕様: 選択された対象(selectedTarget)があればそれ、無ければ解決した対象の先頭。全体攻撃でも同じ(D-148)
public class AbilityExecutor_FocusTarget_Test
{
    // Singleで先頭以外の敵を選択した場合、狙う相手は選択した敵になる
    [Test]
    public void Execute_Single_選択した敵がいるとき狙う相手は選択した敵になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        var ability = CreateAbility(AbilityTarget.Single, created);

        var received = ExecuteAndCaptureRequest(
            ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator,
            selectedTarget: enemies[1]);

        Assert.AreSame(enemies[1], received.FocusTarget);

        DestroyAll(created);
    }

    // Singleで選択が無い場合、狙う相手は対象の先頭(生存している敵の先頭)になる
    [Test]
    public void Execute_Single_選択が無いとき狙う相手は対象の先頭になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        var ability = CreateAbility(AbilityTarget.Single, created);

        var received = ExecuteAndCaptureRequest(
            ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreSame(enemies[0], received.FocusTarget);

        DestroyAll(created);
    }

    // Singleで選択が無く先頭の敵が戦闘不能の場合、狙う相手は実際に対象になった次の生存者になる
    [Test]
    public void Execute_Single_選択が無く先頭の敵が戦闘不能のとき狙う相手は次の生存している敵になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        enemies[0].SetCurrentHp(0);
        var ability = CreateAbility(AbilityTarget.Single, created);

        var received = ExecuteAndCaptureRequest(
            ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreSame(enemies[1], received.FocusTarget);

        DestroyAll(created);
    }

    // 敵の手番(選択が無い)で敵がSingleを使った場合、狙う相手は対象の先頭(プレイヤー側)になる
    [Test]
    public void Execute_敵の手番で選択が無いとき狙う相手は対象の先頭のプレイヤーになる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, player, enemies) =
            CreateContext(enemyCount: 2, created);
        var ability = CreateAbility(AbilityTarget.Single, created);

        var received = ExecuteAndCaptureRequest(
            ability, enemies[0], AllCharacters(player, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreSame(player, received.FocusTarget);

        DestroyAll(created);
    }

    // 全体攻撃(All)で先頭以外の敵を選択していた場合、狙う相手は対象の先頭ではなく選択していた敵になる(D-148)
    [Test]
    public void Execute_All_選択した敵がいるとき狙う相手は選択した敵になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 3, created);
        var ability = CreateAbility(AbilityTarget.All, created);

        var received = ExecuteAndCaptureRequest(
            ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator,
            selectedTarget: enemies[2]);

        Assert.AreSame(enemies[2], received.FocusTarget);

        DestroyAll(created);
    }

    // 全体攻撃(All)で選択が無い場合、狙う相手は対象の先頭(生存している敵の先頭)になる
    [Test]
    public void Execute_All_選択が無いとき狙う相手は対象の先頭になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        var ability = CreateAbility(AbilityTarget.All, created);

        var received = ExecuteAndCaptureRequest(
            ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreSame(enemies[0], received.FocusTarget);

        DestroyAll(created);
    }

    // 全体攻撃(All)で選択が無く先頭の敵が戦闘不能の場合、狙う相手は対象から除外されない次の生存している敵になる
    [Test]
    public void Execute_All_選択が無く先頭の敵が戦闘不能のとき狙う相手は次の生存している敵になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, enemies) =
            CreateContext(enemyCount: 2, created);
        enemies[0].SetCurrentHp(0);
        var ability = CreateAbility(AbilityTarget.All, created);

        var received = ExecuteAndCaptureRequest(
            ability, user, AllCharacters(user, enemies), statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreSame(enemies[1], received.FocusTarget);

        DestroyAll(created);
    }

    // SingleAllyで先頭以外の味方を選択した場合、狙う相手は選んだ味方になる
    [Test]
    public void Execute_SingleAlly_選択した味方がいるとき狙う相手は選んだ味方になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, allies) =
            CreateAllyContext(allyCount: 3, created);
        var ability = CreateAbility(AbilityTarget.SingleAlly, created);

        var received = ExecuteAndCaptureRequest(
            ability, user, allies, statusEffectManager, specialParameterManager, turnOrderCalculator,
            selectedTarget: allies[2]);

        Assert.AreSame(allies[2], received.FocusTarget);

        DestroyAll(created);
    }

    // SingleAllyで選択が無い場合、狙う相手は対象の先頭(生存している味方の先頭)になる
    [Test]
    public void Execute_SingleAlly_選択が無いとき狙う相手は対象の先頭になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, allies) =
            CreateAllyContext(allyCount: 2, created);
        var ability = CreateAbility(AbilityTarget.SingleAlly, created);

        var received = ExecuteAndCaptureRequest(
            ability, user, allies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreSame(allies[0], received.FocusTarget);

        DestroyAll(created);
    }

    // AllAllyで選択が無く先頭の味方が戦闘不能の場合、狙う相手は対象の先頭(次の生存している味方)になる
    [Test]
    public void Execute_AllAlly_選択が無いとき狙う相手は生存している味方の先頭になる()
    {
        var created = new List<Object>();
        var (statusEffectManager, specialParameterManager, turnOrderCalculator, user, allies) =
            CreateAllyContext(allyCount: 3, created);
        allies[0].SetCurrentHp(0);
        var ability = CreateAbility(AbilityTarget.AllAlly, created);

        // 戦闘不能のallies[0]は対象から外れるため、対象の先頭はallies[1]になる(使用者はallies[2])
        var received = ExecuteAndCaptureRequest(
            ability, allies[2], allies, statusEffectManager, specialParameterManager, turnOrderCalculator);

        Assert.AreSame(allies[1], received.FocusTarget);

        DestroyAll(created);
    }

    static AbilityMotionRequest ExecuteAndCaptureRequest(
        AbilityDataAsset ability,
        CharacterStatus user,
        IReadOnlyList<CharacterStatus> characters,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager,
        TurnOrderCalculator turnOrderCalculator,
        CharacterStatus selectedTarget = null)
    {
        var abilityMotionState = new AbilityMotionState();
        AbilityMotionRequest? received = null;
        using var subscription = abilityMotionState.OnMotionRequested.Subscribe(r => received = r);

        AbilityExecutor.Execute(
            ability, user, characters, statusEffectManager, specialParameterManager, turnOrderCalculator, abilityMotionState,
            selectedTarget);

        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return received.Value;
    }

    static (StatusEffectManager, SpecialParameterManager, TurnOrderCalculator, CharacterStatus user, List<CharacterStatus> enemies) CreateContext(int enemyCount, List<Object> created)
    {
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Speed = 10f;
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        created.Add(playerAsset);
        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Speed = 10f;
            enemyAsset.HP = 100;
            EnsureId(enemyAsset);
            created.Add(enemyAsset);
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
        user.SetCurrentHp(100);
        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        foreach (var enemy in enemies)
        {
            enemy.SetCurrentHp(100);
        }

        return (statusEffectManager, specialParameterManager, new TurnOrderCalculator(), user, enemies);
    }

    // SingleAlly/AllAllyの狙う相手を検証するため、味方(プレイヤー)側だけを複数人用意するコンテキスト。使用者は先頭の味方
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

        return (statusEffectManager, specialParameterManager, new TurnOrderCalculator(), allies[0], allies);
    }

    static IReadOnlyList<CharacterStatus> AllCharacters(CharacterStatus player, List<CharacterStatus> enemies)
    {
        var all = new List<CharacterStatus> { player };
        all.AddRange(enemies);
        return all;
    }

    static AbilityDataAsset CreateAbility(AbilityTarget target, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Power = 10f;
        asset.AttackCount = 1;
        asset.Target = target;
        created.Add(asset);
        return asset;
    }

    // OnValidateはCreateInstanceでは自動実行されずIdが空のままになるため、明示的に呼び出す
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }
}
