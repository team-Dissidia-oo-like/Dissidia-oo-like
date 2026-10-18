using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// AbilityExecutorがアビリティで状態効果を付けるとき、使用者を付与したキャラ(ActiveStatusEffect.Source)として渡すことを、
// 設計書(Spec-Documents システム/状態効果/トラップ.md 登場クラス・設計判断/状態効果/トラップ.md D-160)に沿って検証する。
// 設計書に無い前提: ActiveStatusEffect.Source は CharacterStatus 型
public class AbilityExecutor_Source_Test
{
    List<Object> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // アビリティのTriggeredDebuffsで対象に付いたデバフは、付与したキャラとして使用者を記録する
    [Test]
    public void Execute_対象に付けたデバフのSourceは使用者()
    {
        var (statusEffectManager, specialParameterManager, user, enemies, characters) = CreateContext(enemyCount: 1);
        var ability = CreateAbility(AbilityTarget.Single);
        ability.TriggeredDebuffs = new[] { CreateDebuff("（トラップ）サンダークレイモア") };

        AbilityExecutor.Execute(ability, user, characters, statusEffectManager, specialParameterManager, new TurnOrderCalculator(), new AbilityMotionState());

        Assert.AreSame(user, statusEffectManager.GetActiveEffects(enemies[0].Id).Single().Source);
    }

    // 全体アビリティで敵全員に付いたデバフは、どの敵のものも付与したキャラとして使用者を記録する
    [Test]
    public void Execute_全体アビリティで全員に付けたデバフのSourceは使用者()
    {
        var (statusEffectManager, specialParameterManager, user, enemies, characters) = CreateContext(enemyCount: 2);
        var ability = CreateAbility(AbilityTarget.All);
        ability.TriggeredDebuffs = new[] { CreateDebuff("（トラップ）コメット") };

        AbilityExecutor.Execute(ability, user, characters, statusEffectManager, specialParameterManager, new TurnOrderCalculator(), new AbilityMotionState());

        Assert.IsTrue(enemies.All(e => statusEffectManager.GetActiveEffects(e.Id).Single().Source == user));
    }

    // アビリティのTriggeredBuffsで使用者自身に付いたバフは、付与したキャラとして使用者を記録する
    [Test]
    public void Execute_自分に付けたバフのSourceは使用者()
    {
        var (statusEffectManager, specialParameterManager, user, _, characters) = CreateContext(enemyCount: 1);
        var ability = CreateAbility(AbilityTarget.Single);
        ability.TriggeredBuffs = new[] { CreateBuff("加速") };

        AbilityExecutor.Execute(ability, user, characters, statusEffectManager, specialParameterManager, new TurnOrderCalculator(), new AbilityMotionState());

        Assert.AreSame(user, statusEffectManager.GetActiveEffects(user.Id).Single().Source);
    }

    (StatusEffectManager, SpecialParameterManager, CharacterStatus user, List<CharacterStatus> enemies, IReadOnlyList<CharacterStatus> characters)
        CreateContext(int enemyCount)
    {
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Speed = 10f;
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Speed = 10f;
            enemyAsset.HP = 100;
            EnsureId(enemyAsset);
            _created.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            enemyPairs);

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);

        var characters = battleMemberManager.Characters;
        foreach (var character in characters)
        {
            character.SetCurrentHp(100);
        }
        var user = characters.First(c => c.Team == CharacterTeam.Player);
        var enemies = characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();

        return (statusEffectManager, new SpecialParameterManager(), user, enemies, characters);
    }

    AbilityDataAsset CreateAbility(AbilityTarget target)
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Power = 10f;
        asset.AttackCount = 1;
        asset.Target = target;
        _created.Add(asset);
        return asset;
    }

    BuffDataAsset CreateBuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        _created.Add(asset);
        return asset;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとDictionaryのキーに使えない(nullになる)ため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
