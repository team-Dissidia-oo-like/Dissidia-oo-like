using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// 絶対の大魔導士による誘発の予約(TrapTrigger)から、トラップの発動の要求を作る TrapExecutor.CreateTriggeredRequest の検証。
// 根拠: チケット#324の実装方針「追加・変更するもの 2.・4.」「期待される挙動(テストの観点) - TrapExecutor.CreateTriggeredRequest」
// 実装方針に無い前提(シグネチャの細部):
// - TrapTrigger のコンストラクタは (CharacterStatus bearer, ActiveStatusEffect trap) の順
// - CreateTriggeredRequest は static で AbilityMotionRequest?(Nullable)を返す
// - Source=null・BaseAbility=null のときの警告は既存の CreateRequests と同じく Debug.LogWarning で1回出る(「警告の出し方は既存どおり」)
// - 「AllOfTeam で生存者0」は Bearer が生きている限り起き得ない(Bearer 自身が生存者)ため、Bearer が倒れているケースで代表する
public class TrapExecutor_CreateTriggeredRequest_Test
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

    // フィクスチャが実際のゲームと同じ前提(トラップの付与者・Bearerが実在し生存している)であることの確認
    [Test]
    public void フィクスチャ_付与者とBearerが実在し生存している()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 2);

        Assert.IsNotNull(mage);
        Assert.IsFalse(string.IsNullOrEmpty(mage.Id));
        Assert.IsTrue(characters.All(c => c.IsAlive));
        Assert.AreEqual(2, enemies.Count);
    }

    // Bearer が生きていて Self のトラップなら、要求を1件作り、対象は Bearer だけ
    [Test]
    public void CreateTriggeredRequest_Selfなら対象はBearerだけ()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 2);
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self));

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters);

        Assert.IsTrue(request.HasValue);
        CollectionAssert.AreEquivalent(new[] { enemies[0] }, request.Value.Hits[0].TargetDamages.Select(d => d.Target).ToArray());
    }

    // 要求の名前はトラップの名前で、行為者はトラップを付けたキャラ(Source)
    [Test]
    public void CreateTriggeredRequest_名前はトラップ名で行為者はSource()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self));

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters).Value;

        Assert.AreEqual("（トラップ）サンダークレイモア", request.AbilityName);
        Assert.AreEqual(mage.Id, request.ActorId);
    }

    // ヒット数はトラップの攻撃回数どおり
    [Test]
    public void CreateTriggeredRequest_ヒット数はトラップの攻撃回数()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self);
        trap.AttackCount = 3;
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, trap);

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters).Value;

        Assert.AreEqual(3, request.Hits.Count);
    }

    // ダメージは既存の式(元のアビリティの1発分 × 倍率0.7)と同じ。付与者の発動時点の攻撃力を使う
    [Test]
    public void CreateTriggeredRequest_ダメージは既存と同じ式()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        mage.Attack = 30f;
        enemies[0].Defense = 30f;
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 100f));

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters).Value;

        // (100 + 30 - 30) × 0.7 = 70
        Assert.AreEqual(70, request.Hits[0].TargetDamages.Single().Damage);
    }

    // AllOfTeam のトラップは、Bearer の陣営の生存者全員が対象(倒れている仲間・相手の陣営は含まない)
    [Test]
    public void CreateTriggeredRequest_AllOfTeamならBearerの陣営の生存者が対象()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 3);
        enemies[2].SetCurrentHp(0);
        var trigger = ApplyAndCreateTrigger(manager, enemies[1], mage, CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam));

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters).Value;

        CollectionAssert.AreEquivalent(new[] { enemies[0], enemies[1] }, request.Hits[0].TargetDamages.Select(d => d.Target).ToArray());
    }

    // Bearer が倒れていれば、Self なら要求を作らない
    [Test]
    public void CreateTriggeredRequest_Bearerが倒れていればSelfはnull()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 2);
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self));
        enemies[0].SetCurrentHp(0);

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters);

        Assert.IsFalse(request.HasValue);
    }

    // Bearer が倒れていれば、AllOfTeam でも(他の仲間が生きていても)要求を作らない
    [Test]
    public void CreateTriggeredRequest_Bearerが倒れていればAllOfTeamもnull()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 2);
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam));
        enemies[0].SetCurrentHp(0);

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters);

        Assert.IsFalse(request.HasValue);
    }

    // 付与したキャラ(Source)が記録されていないトラップは、警告を出して要求を作らない
    [Test]
    public void CreateTriggeredRequest_Sourceがnullならnull()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self));
        var trigger = new TrapTrigger(enemies[0], manager.GetActiveEffects(enemies[0].Id).Single());
        LogAssert.Expect(LogType.Warning, new Regex(".*"));

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters);

        Assert.IsFalse(request.HasValue);
    }

    // 元のアビリティ(BaseAbility)が無いトラップは、警告を出して要求を作らない
    [Test]
    public void CreateTriggeredRequest_BaseAbilityがnullならnull()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self);
        trap.BaseAbility = null;
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, trap);
        LogAssert.Expect(LogType.Warning, new Regex(".*"));

        var request = TrapExecutor.CreateTriggeredRequest(trigger, characters);

        Assert.IsFalse(request.HasValue);
    }

    // 要求を作っても、トラップは解除されず持続ターンも減らない
    [Test]
    public void CreateTriggeredRequest_要求を作ってもトラップは残る()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, duration: 3));

        TrapExecutor.CreateTriggeredRequest(trigger, characters);

        var remaining = manager.GetActiveEffects(enemies[0].Id).Single();
        Assert.AreSame(trigger.Trap, remaining);
        Assert.AreEqual(3, remaining.RemainingTurns);
    }

    // 既存の CreateRequests と同じトラップを同じ状況で作った要求は、名前・ヒット数・ダメージが一致する(切り出し後も既存の挙動が変わらない)
    [Test]
    public void CreateTriggeredRequest_CreateRequestsと同じ内容の要求になる()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        mage.Attack = 20f;
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 50f);
        trap.AttackCount = 2;
        var trigger = ApplyAndCreateTrigger(manager, enemies[0], mage, trap);

        var triggered = TrapExecutor.CreateTriggeredRequest(trigger, characters).Value;
        var regular = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.AreEqual(regular.AbilityName, triggered.AbilityName);
        Assert.AreEqual(regular.ActorId, triggered.ActorId);
        CollectionAssert.AreEqual(
            regular.Hits.Select(h => h.TargetDamages.Single().Damage).ToArray(),
            triggered.Hits.Select(h => h.TargetDamages.Single().Damage).ToArray());
    }

    TrapTrigger ApplyAndCreateTrigger(StatusEffectManager manager, CharacterStatus bearer, CharacterStatus source, TrapDebuffDataAsset trap)
    {
        Assert.IsTrue(manager.TryApply(bearer.Id, trap, source), "前提: トラップが付いている");
        return new TrapTrigger(bearer, manager.GetActiveEffects(bearer.Id).Single(e => e.Asset == trap));
    }

    // 魔術師(トラップを付ける側)のプレイヤー1人と、enemyCount体の敵を用意する。全員HP100・攻撃力0・防御力0
    (StatusEffectManager manager, CharacterStatus mage, List<CharacterStatus> enemies, IReadOnlyList<CharacterStatus> characters)
        CreateBattle(int enemyCount)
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
        var enemies = characters.Where(c => c.Team == CharacterTeam.Enemy).OrderBy(c => c.Name).ToList();
        foreach (var character in characters)
        {
            character.SetCurrentHp(100);
        }

        return (manager, mage, enemies, characters);
    }

    TrapDebuffDataAsset CreateTrap(string name, TrapScope scope, float basePower = 10f, int duration = 3)
    {
        var baseAbility = ScriptableObject.CreateInstance<AbilityDataAsset>();
        baseAbility.Name = name + "の元のアビリティ";
        baseAbility.Power = basePower;
        baseAbility.AttackCount = 1;
        baseAbility.Attribute = AttributeType.None;
        baseAbility.AttackType = AttackType.Magic;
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

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとStatusEffectManager内のDictionaryのキーに使えない(nullになる)ため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
