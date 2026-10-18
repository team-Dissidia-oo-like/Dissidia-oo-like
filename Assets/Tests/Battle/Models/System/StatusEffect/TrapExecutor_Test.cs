using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// 手番のキャラに付いたトラップから、トラップごとのモーション要求を作るTrapExecutorを、
// 設計書(Spec-Documents システム/状態効果/トラップ.md・設計判断/状態効果/トラップ.md D-159/D-160)に沿って検証する。
// 設計書に無い前提(シグネチャの細部):
// - TrapExecutor は static クラスで、IReadOnlyList<AbilityMotionRequest> CreateRequests(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, StatusEffectManager statusEffectManager)
// - TrapDebuffDataAsset のフィールドは BaseAbility(元のアビリティ)・PowerMultiplier(倍率)・AttackCount(攻撃回数)・Scope(TrapScope)・EffectPrefab(GameObject)
// - StatusEffectManager.TryApply(string characterId, StatusEffectDataAsset effect, CharacterStatus source = null)
// - AbilityMotionRequest.EffectPrefab(GameObject)。AbilityName にはトラップの名前が入る
// - ダメージは「AbilityExecutorと同じ式の1発分 × 倍率」(倍率は威力ではなく1発分のダメージに掛ける)。丸め順の差が出ないよう、期待値は割り切れる値で組む
public class TrapExecutor_Test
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

    // トラップが1つも付いていないキャラの手番では、要求を1つも作らない
    [Test]
    public void CreateRequests_トラップが無ければ要求を作らない()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(0, requests.Count);
    }

    // トラップ以外のデバフ・バフは、付与したキャラが記録されていても発動の対象にならない
    [Test]
    public void CreateRequests_トラップ以外の状態効果は無視する()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateDebuff("攻撃力ダウン"), mage);
        manager.TryApply(enemies[0].Id, CreateBuff("加速"), mage);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(0, requests.Count);
    }

    // トラップが1つ付いていれば、要求を1つ作る
    [Test]
    public void CreateRequests_トラップが1つなら要求を1つ作る()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self), mage);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(1, requests.Count);
    }

    // 1人が複数のトラップを持っていれば、付いた順(AppliedOrder順)に要求が並ぶ
    [Test]
    public void CreateRequests_複数のトラップは付いた順に並ぶ()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var first = CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam);
        var second = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self);
        manager.TryApply(enemies[0].Id, first, mage);
        manager.TryApply(enemies[0].Id, second, mage);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        CollectionAssert.AreEqual(new[] { first.Name, second.Name }, requests.Select(r => r.AbilityName).ToArray());
    }

    // 間にトラップ以外の効果が挟まっていても、トラップだけが付いた順に並ぶ
    [Test]
    public void CreateRequests_トラップ以外を挟んでもトラップだけが付いた順に並ぶ()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var first = CreateTrap("トラップA", TrapScope.Self);
        var second = CreateTrap("トラップB", TrapScope.Self);
        manager.TryApply(enemies[0].Id, first, mage);
        manager.TryApply(enemies[0].Id, CreateDebuff("攻撃力ダウン"), mage);
        manager.TryApply(enemies[0].Id, second, mage);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        CollectionAssert.AreEqual(new[] { first.Name, second.Name }, requests.Select(r => r.AbilityName).ToArray());
    }

    // 手番のキャラ以外に付いているトラップは、その手番では発動しない
    [Test]
    public void CreateRequests_他のキャラに付いたトラップは発動しない()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 2);
        manager.TryApply(enemies[1].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self), mage);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(0, requests.Count);
    }

    // 単体(Self)のトラップは、トラップが付いている本人だけに当たる(同じ陣営の他のキャラには当たらない)
    [Test]
    public void CreateRequests_単体のトラップは本人だけに当たる()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 2);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self), mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        CollectionAssert.AreEquivalent(new[] { enemies[0] }, request.Hits[0].TargetDamages.Select(d => d.Target).ToArray());
    }

    // 全体(AllOfTeam)のトラップは、本人を含む本人の陣営の生存者全員に当たる(相手の陣営には当たらない)
    [Test]
    public void CreateRequests_全体のトラップは本人の陣営の全員に当たる()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 3);
        manager.TryApply(enemies[1].Id, CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam), mage);

        var request = TrapExecutor.CreateRequests(enemies[1], characters, manager).Single();

        CollectionAssert.AreEquivalent(enemies, request.Hits[0].TargetDamages.Select(d => d.Target).ToArray());
    }

    // 全体のトラップは、本人の陣営のうち倒れているキャラを対象から外す
    [Test]
    public void CreateRequests_全体のトラップは倒れている仲間を対象から外す()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 3);
        enemies[2].SetCurrentHp(0);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam), mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        CollectionAssert.AreEquivalent(new[] { enemies[0], enemies[1] }, request.Hits[0].TargetDamages.Select(d => d.Target).ToArray());
    }

    // 全体のトラップで、本人の陣営に生存者が1人もいなければ要求を作らない
    [Test]
    public void CreateRequests_全体のトラップで生存者がいなければ要求を作らない()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 2);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam), mage);
        foreach (var enemy in enemies)
        {
            enemy.SetCurrentHp(0);
        }

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(0, requests.Count);
    }

    // 味方(プレイヤー)にトラップが付いた場合も、味方の手番で同じように発動し、味方の陣営に当たる
    [Test]
    public void CreateRequests_味方に付いたトラップも味方の陣営に当たる()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(mage.Id, CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam), enemies[0]);

        var request = TrapExecutor.CreateRequests(mage, characters, manager).Single();

        CollectionAssert.AreEquivalent(new[] { mage }, request.Hits[0].TargetDamages.Select(d => d.Target).ToArray());
    }

    (StatusEffectManager manager, CharacterStatus mage, List<CharacterStatus> enemies, IReadOnlyList<CharacterStatus> characters)
        CreateBattle(int enemyCount)
    {
        var (manager, mage, enemies, characters, _) = CreateBattleWithTurnManager(enemyCount);
        return (manager, mage, enemies, characters);
    }

    // 魔術師(トラップを付ける側)のプレイヤー1人と、enemyCount体の敵を用意する。全員HP100・攻撃力0・防御力0
    (StatusEffectManager manager, CharacterStatus mage, List<CharacterStatus> enemies, IReadOnlyList<CharacterStatus> characters, TurnManager turnManager)
        CreateBattleWithTurnManager(int enemyCount)
    {
        var mageAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        mageAsset.Name = "Mage";
        mageAsset.Speed = 10f;
        mageAsset.HP = 100;
        EnsureId(mageAsset);
        _created.Add(mageAsset);

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Name = $"Enemy{i}";
            enemyAsset.Speed = 10f;
            enemyAsset.HP = 100;
            EnsureId(enemyAsset);
            _created.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(mageAsset, 0) },
            enemyPairs);

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new StatusEffectManager(turnManager, battleMemberManager);

        var characters = battleMemberManager.Characters;
        var mage = characters.First(c => c.Team == CharacterTeam.Player);
        var enemies = characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        foreach (var character in characters)
        {
            character.SetCurrentHp(100);
        }

        return (manager, mage, enemies, characters, turnManager);
    }

    TrapDebuffDataAsset CreateTrap(
        string name,
        TrapScope scope,
        float basePower = 10f,
        int baseAttackCount = 1,
        AttributeType attribute = AttributeType.None,
        AttackType attackType = AttackType.Magic,
        int duration = 3)
    {
        var baseAbility = ScriptableObject.CreateInstance<AbilityDataAsset>();
        baseAbility.Name = name + "の元のアビリティ";
        baseAbility.Power = basePower;
        baseAbility.AttackCount = baseAttackCount;
        baseAbility.Attribute = attribute;
        baseAbility.AttackType = attackType;
        baseAbility.Target = scope == TrapScope.Self ? AbilityTarget.Single : AbilityTarget.All;
        _created.Add(baseAbility);

        var trap = ScriptableObject.CreateInstance<TrapDebuffDataAsset>();
        trap.Name = name;
        trap.DurationTurns = duration;
        trap.Frame = EffectFrame.None;
        trap.Category = DebuffCategory.Trap;
        trap.BaseAbility = baseAbility;
        trap.Scope = scope;
        _created.Add(trap);
        return trap;
    }

    DebuffDataAsset CreateDebuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    BuffDataAsset CreateBuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとStatusEffectManager内のDictionaryのキーに使えない(nullになる)ため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
