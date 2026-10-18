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

    // 1発のダメージは、元のアビリティの1発分(威力 + 付与したキャラの攻撃力 - 対象の防御力)に既定の倍率0.7を掛けたもの
    [Test]
    public void CreateRequests_ダメージは元のアビリティの1発分に既定の倍率を掛けたもの()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        mage.Attack = 30f;
        enemies[0].Defense = 30f;
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 100f);
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        // (100 + 30 - 30) × 0.7 = 70
        Assert.AreEqual(70, request.Hits[0].TargetDamages.Single().Damage);
    }

    // 付与したキャラの攻撃力は付与した時点ではなく、要求を作る(発動する)時点の値を使う
    [Test]
    public void CreateRequests_付与したキャラの発動時点の攻撃力で計算する()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        mage.Attack = 0f;
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 50f);
        manager.TryApply(enemies[0].Id, trap, mage);
        mage.Attack = 50f;

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        // 付与時の攻撃力なら (50 + 0) × 0.7 = 35、発動時の攻撃力なら (50 + 50) × 0.7 = 70
        Assert.AreEqual(70, request.Hits[0].TargetDamages.Single().Damage);
    }

    // 倍率はトラップごとのデータで変えられ、その値が使われる
    [Test]
    public void CreateRequests_データで変えた倍率が使われる()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 100f);
        trap.PowerMultiplier = 0.5f;
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.AreEqual(50, request.Hits[0].TargetDamages.Single().Damage);
    }

    // ダメージ計算には元のアビリティの属性が使われ、対象の属性耐性が効く
    [Test]
    public void CreateRequests_元のアビリティの属性で対象の耐性が効く()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        enemies[0].AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Thunder, Value = 0.5f },
        };
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 100f, attribute: AttributeType.Thunder);
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        // 100 × (1 - 0.5) × 0.7 = 35
        Assert.AreEqual(35, request.Hits[0].TargetDamages.Single().Damage);
    }

    // ダメージ計算には元のアビリティの攻撃種別が使われ、対象の攻撃種別耐性が効く
    [Test]
    public void CreateRequests_元のアビリティの攻撃種別で対象の耐性が効く()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        enemies[0].AttackTypeResistance = new List<AttackTypeResistanceEntry>
        {
            new AttackTypeResistanceEntry { Type = AttackType.Magic, Value = 0.5f },
        };
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 100f, attackType: AttackType.Magic);
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        // 100 × (1 - 0.5) × 0.7 = 35
        Assert.AreEqual(35, request.Hits[0].TargetDamages.Single().Damage);
    }

    // 要求の属性・攻撃種別は元のアビリティのもの(HPストッパーの解除条件の評価に使われる)
    [Test]
    public void CreateRequests_要求の属性と攻撃種別は元のアビリティのもの()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, attribute: AttributeType.Thunder, attackType: AttackType.Magic);
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.AreEqual(AttributeType.Thunder, request.Attribute);
        Assert.AreEqual(AttackType.Magic, request.AttackType);
    }

    // 既定の攻撃回数は1で、ヒットは1つだけ作られる
    [Test]
    public void CreateRequests_既定の攻撃回数ではヒットが1つ()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self), mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.AreEqual(1, request.Hits.Count);
    }

    // 攻撃回数をデータで変えると、その回数どおりのヒットが作られる(元のアビリティの攻撃回数ではない)
    [Test]
    public void CreateRequests_データの攻撃回数どおりのヒット数になる()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, baseAttackCount: 5);
        trap.AttackCount = 3;
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.AreEqual(3, request.Hits.Count);
    }

    // 要求の行為者はトラップを付けたキャラ(手番のキャラではない)
    [Test]
    public void CreateRequests_要求の行為者は付与したキャラ()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self), mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.AreEqual(mage.Id, request.ActorId);
    }

    // トラップの要求はステート名が空(付与したキャラのモーションを再生しない)
    [Test]
    public void CreateRequests_要求のステート名は空()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self);
        trap.BaseAbility.MotionStateName = "Thunder";
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.IsTrue(string.IsNullOrEmpty(request.MotionStateName), $"ステート名は空のはず: {request.MotionStateName}");
    }

    // トラップの要求は、トラップのデータに設定した演出のプレハブを持つ
    [Test]
    public void CreateRequests_要求はトラップの演出プレハブを持つ()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self);
        var prefab = new GameObject("TrapEffect");
        _created.Add(prefab);
        trap.EffectPrefab = prefab;
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.AreSame(prefab, request.EffectPrefab);
    }

    // トラップの要求の名前(表示されるアビリティ名)はトラップの名前
    [Test]
    public void CreateRequests_要求の名前はトラップの名前()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var trap = CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self);
        trap.BaseAbility.Name = "1-サンダークレイモア";
        manager.TryApply(enemies[0].Id, trap, mage);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        Assert.AreEqual("（トラップ）サンダークレイモア", request.AbilityName);
    }

    // 付与したキャラが倒れていても、トラップは発動する
    [Test]
    public void CreateRequests_付与したキャラが倒れていても発動する()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self), mage);
        mage.SetCurrentHp(0);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(1, requests.Count);
    }

    // 付与したキャラが倒れていても、そのキャラの残っている攻撃力でダメージを計算する
    [Test]
    public void CreateRequests_付与したキャラが倒れていてもその攻撃力で計算する()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        mage.Attack = 50f;
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 50f), mage);
        mage.SetCurrentHp(0);

        var request = TrapExecutor.CreateRequests(enemies[0], characters, manager).Single();

        // (50 + 50) × 0.7 = 70
        Assert.AreEqual(70, request.Hits[0].TargetDamages.Single().Damage);
    }

    // 付与したキャラが記録されていない(null)トラップは飛ばし、要求を作らない
    [Test]
    public void CreateRequests_付与したキャラがnullのトラップは飛ばす()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self));

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(0, requests.Count);
    }

    // 付与したキャラがnullのトラップを飛ばしても、他のトラップは発動する
    [Test]
    public void CreateRequests_付与したキャラがnullのトラップを飛ばしても他のトラップは発動する()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        var withoutSource = CreateTrap("トラップA", TrapScope.Self);
        var withSource = CreateTrap("トラップB", TrapScope.Self);
        manager.TryApply(enemies[0].Id, withoutSource);
        manager.TryApply(enemies[0].Id, withSource, mage);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        CollectionAssert.AreEqual(new[] { withSource.Name }, requests.Select(r => r.AbilityName).ToArray());
    }

    // 付与したキャラがnullのトラップを飛ばすときは、警告を出す
    [Test]
    public void CreateRequests_付与したキャラがnullのトラップを飛ばすときは警告を出す()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self));
        LogAssert.Expect(LogType.Warning, new Regex(".*"));

        // 警告の文言は設計書に無いので問わない。Expectした警告が出なければテスト終了時に失敗する
        TrapExecutor.CreateRequests(enemies[0], characters, manager);
    }

    // 要求を作っただけではHPは減らない(HPへの反映はAbilityMotionStateのNotifyHitの時点)
    [Test]
    public void CreateRequests_要求を作っただけではHPは減らない()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 100f), mage);

        TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(100, enemies[0].CurrentHp.CurrentValue);
    }

    // 要求を作っても(発動しても)トラップの持続ターンは減らない
    [Test]
    public void CreateRequests_発動しても持続ターンは減らない()
    {
        var (manager, mage, enemies, characters) = CreateBattle(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, duration: 3), mage);

        TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(3, manager.GetActiveEffects(enemies[0].Id).Single().RemainingTurns);
    }

    // 持続3ターンのトラップは、本人の手番が2回終わった後(残り1ターン)でもまだ発動する
    [Test]
    public void CreateRequests_持続ターンが残っている間は発動する()
    {
        var (manager, mage, enemies, characters, turnManager) = CreateBattleWithTurnManager(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, duration: 3), mage);
        turnManager.EndTurn(enemies[0]);
        turnManager.EndTurn(enemies[0]);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(1, requests.Count);
    }

    // 持続3ターンのトラップは、本人の手番が3回終わると切れて発動しなくなる(発動回数の上限は付けたターン数)
    [Test]
    public void CreateRequests_持続ターンが切れたら発動しない()
    {
        var (manager, mage, enemies, characters, turnManager) = CreateBattleWithTurnManager(enemyCount: 1);
        manager.TryApply(enemies[0].Id, CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, duration: 3), mage);
        turnManager.EndTurn(enemies[0]);
        turnManager.EndTurn(enemies[0]);
        turnManager.EndTurn(enemies[0]);

        var requests = TrapExecutor.CreateRequests(enemies[0], characters, manager);

        Assert.AreEqual(0, requests.Count);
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
