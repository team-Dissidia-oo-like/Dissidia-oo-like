using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

// HPストッパー解除時の全回復(チケット#400)のうち、HpStopperManagerが作る全回復の要求(CreateFullHealRequest)と、
// その要求をAbilityMotionStateで再生したときのHPの結果を検証する。
// 根拠: チケット#400 実装方針「仕様」「変更・追加するクラスとメソッド > HpStopperManager」
// - 対象は生存しているプレイヤー側キャラ全員。敵・戦闘不能(HP0)の味方は含めない
// - 回復量は一律 FullHealAmount(999)、isHeal: true。Hitsは1件で、対象1体につき1件の内訳
// - MotionStateName・AbilityName・ActorIdは空文字列。EffectPrefabはコンストラクタで受け取ったプレハブ(未設定ならnull)
// - 生存しているプレイヤー側キャラがいなければnull。このメソッド自体はHPを変えない(反映はNotifyHitの時点)
// フィクスチャ: プレイヤー3人(最大HPはそれぞれ別の値)と、HPストッパーを持つ敵1体。敵のHPはストッパーのStopHpちょうどにしておき、
// ダメージを受けたら解除条件の評価対象になる状態にする(全回復の要求が解除条件の評価に影響しないことの確認用)
public class HpStopperManager_FullHeal_Test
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
            if (obj != null) Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // 全回復の回復量は仕様値の999として公開されている
    [Test]
    public void FullHealAmount_999である()
    {
        Assert.AreEqual(999, HpStopperManager.FullHealAmount);
    }

    // 対象が複数いても、全回復の要求のHitsは1件にまとまっている
    [Test]
    public void CreateFullHealRequest_Hitsは1件()
    {
        var battle = CreateBattle();

        var request = battle.Manager.CreateFullHealRequest();

        Assert.IsTrue(request.HasValue);
        Assert.AreEqual(1, request.Value.Hits.Count);
    }

    // 対象は生存しているプレイヤー側キャラ全員で、1体につき1件ずつ内訳がある(敵は含まない)
    [Test]
    public void CreateFullHealRequest_対象は生存しているプレイヤー全員で1体1件()
    {
        var battle = CreateBattle();

        var request = battle.Manager.CreateFullHealRequest();

        var targets = request.Value.Hits.Single().TargetDamages.Select(td => td.Target).ToList();
        CollectionAssert.AreEquivalent(battle.Players, targets);
    }

    // 生存している敵は全回復の対象に含まれない
    [Test]
    public void CreateFullHealRequest_敵は対象に含まれない()
    {
        var battle = CreateBattle();
        Assert.IsTrue(battle.Enemy.IsAlive, "事前条件: 敵は生存しているはず");

        var request = battle.Manager.CreateFullHealRequest();

        var targets = request.Value.Hits.Single().TargetDamages.Select(td => td.Target);
        CollectionAssert.DoesNotContain(targets, battle.Enemy);
    }

    // 戦闘不能(HP0)の味方は対象に含めない(蘇生しない)
    [Test]
    public void CreateFullHealRequest_戦闘不能の味方は対象に含まれない()
    {
        var battle = CreateBattle();
        var dead = battle.Players[1];
        dead.SetCurrentHp(0);

        var request = battle.Manager.CreateFullHealRequest();

        var targets = request.Value.Hits.Single().TargetDamages.Select(td => td.Target).ToList();
        CollectionAssert.DoesNotContain(targets, dead);
        CollectionAssert.AreEquivalent(battle.Players.Where(p => p != dead), targets);
    }

    // HPが満タンの味方も対象に含める
    [Test]
    public void CreateFullHealRequest_HPが満タンの味方も対象に含まれる()
    {
        var battle = CreateBattle();
        var full = battle.Players[0];
        full.SetCurrentHp(full.MaxHp);

        var request = battle.Manager.CreateFullHealRequest();

        var targets = request.Value.Hits.Single().TargetDamages.Select(td => td.Target);
        CollectionAssert.Contains(targets, full);
    }

    // HP1(瀕死)の味方も対象に含める(生存の境界)
    [Test]
    public void CreateFullHealRequest_HP1の味方も対象に含まれる()
    {
        var battle = CreateBattle();
        var dying = battle.Players[2];
        dying.SetCurrentHp(1);

        var request = battle.Manager.CreateFullHealRequest();

        var targets = request.Value.Hits.Single().TargetDamages.Select(td => td.Target);
        CollectionAssert.Contains(targets, dying);
    }

    // 各内訳の回復量は一律FullHealAmount(HPが満タンの味方も同じ)
    [Test]
    public void CreateFullHealRequest_回復量は全員FullHealAmount()
    {
        var battle = CreateBattle();
        battle.Players[0].SetCurrentHp(battle.Players[0].MaxHp);

        var request = battle.Manager.CreateFullHealRequest();

        var amounts = request.Value.Hits.Single().TargetDamages.Select(td => td.Damage);
        Assert.That(amounts, Is.All.EqualTo(HpStopperManager.FullHealAmount));
    }

    // 各内訳は回復(isHeal: true)である
    [Test]
    public void CreateFullHealRequest_内訳はすべて回復()
    {
        var battle = CreateBattle();

        var request = battle.Manager.CreateFullHealRequest();

        Assert.That(request.Value.Hits.Single().TargetDamages.Select(td => td.IsHeal), Is.All.True);
    }

    // 行為者のモーションを出さない経路にするため、MotionStateNameは空文字列
    [Test]
    public void CreateFullHealRequest_MotionStateNameは空文字列()
    {
        var battle = CreateBattle();

        var request = battle.Manager.CreateFullHealRequest();

        Assert.AreEqual(string.Empty, request.Value.MotionStateName);
    }

    // 技名表示を出さないため、AbilityNameは空文字列
    [Test]
    public void CreateFullHealRequest_AbilityNameは空文字列()
    {
        var battle = CreateBattle();

        var request = battle.Manager.CreateFullHealRequest();

        Assert.AreEqual(string.Empty, request.Value.AbilityName);
    }

    // 行為者がいないため、ActorIdは空文字列
    [Test]
    public void CreateFullHealRequest_ActorIdは空文字列()
    {
        var battle = CreateBattle();

        var request = battle.Manager.CreateFullHealRequest();

        Assert.AreEqual(string.Empty, request.Value.ActorId);
    }

    // EffectPrefabはコンストラクタで受け取った全回復エフェクトのプレハブ
    [Test]
    public void CreateFullHealRequest_EffectPrefabはコンストラクタで渡したプレハブ()
    {
        var prefab = new GameObject("FullHealEffect");
        _created.Add(prefab);
        var battle = CreateBattle(prefab);

        var request = battle.Manager.CreateFullHealRequest();

        Assert.AreSame(prefab, request.Value.EffectPrefab);
    }

    // 既存の2引数コンストラクタで作った場合(プレハブ未設定)は、EffectPrefabはnull
    [Test]
    public void CreateFullHealRequest_プレハブ未設定ならEffectPrefabはnull()
    {
        var battle = CreateBattle(useTwoArgConstructor: true);

        var request = battle.Manager.CreateFullHealRequest();

        Assert.IsTrue(request.HasValue);
        Assert.IsNull(request.Value.EffectPrefab);
    }

    // 生存しているプレイヤー側キャラが1体もいなければnullを返す(敵が生存していても)
    [Test]
    public void CreateFullHealRequest_生存しているプレイヤーがいなければnull()
    {
        var battle = CreateBattle();
        foreach (var player in battle.Players) player.SetCurrentHp(0);
        Assert.IsTrue(battle.Enemy.IsAlive, "事前条件: 敵は生存しているはず");

        var request = battle.Manager.CreateFullHealRequest();

        Assert.IsFalse(request.HasValue);
    }

    // 生存しているプレイヤーが1人だけなら、その1人だけを対象にした要求を返す(nullにならない境界)
    [Test]
    public void CreateFullHealRequest_生存しているプレイヤーが1人なら1人だけが対象()
    {
        var battle = CreateBattle();
        battle.Players[0].SetCurrentHp(0);
        battle.Players[1].SetCurrentHp(0);

        var request = battle.Manager.CreateFullHealRequest();

        Assert.IsTrue(request.HasValue);
        CollectionAssert.AreEqual(new[] { battle.Players[2] }, request.Value.Hits.Single().TargetDamages.Select(td => td.Target).ToArray());
    }

    // 要求を作るだけではHPは変わらない(反映はAbilityMotionState.NotifyHitの時点)
    [Test]
    public void CreateFullHealRequest_要求を作るだけではHPは変わらない()
    {
        var battle = CreateBattle();
        battle.Players[0].SetCurrentHp(10);
        var before = battle.Characters.Select(c => c.CurrentHp.CurrentValue).ToList();

        battle.Manager.CreateFullHealRequest();

        CollectionAssert.AreEqual(before, battle.Characters.Select(c => c.CurrentHp.CurrentValue).ToList());
    }

    // 全回復の要求をAbilityMotionStateに出すだけ(NotifyHit前)では、まだHPは変わらない
    [Test]
    public void 全回復の要求_ヒット前はHPが変わらない()
    {
        var battle = CreateBattle();
        battle.Players[0].SetCurrentHp(10);

        battle.AbilityMotionState.RequestMotion(battle.Manager.CreateFullHealRequest().Value);

        Assert.AreEqual(10, battle.Players[0].CurrentHp.CurrentValue);
    }

    // HPが減っている味方は、ヒットの時点で最大HPまで回復する
    [Test]
    public void 全回復の要求_ヒットでHPが減っている味方は最大HPになる()
    {
        var battle = CreateBattle();
        var damaged = battle.Players[0];
        damaged.SetCurrentHp(damaged.MaxHp / 2);

        PlayFullHeal(battle);

        Assert.AreEqual(damaged.MaxHp, damaged.CurrentHp.CurrentValue);
    }

    // HP1(瀕死)の味方も、ヒットの時点で最大HPまで回復する
    [Test]
    public void 全回復の要求_ヒットでHP1の味方は最大HPになる()
    {
        var battle = CreateBattle();
        var dying = battle.Players[1];
        dying.SetCurrentHp(1);

        PlayFullHeal(battle);

        Assert.AreEqual(dying.MaxHp, dying.CurrentHp.CurrentValue);
    }

    // 最大HPがFullHealAmountちょうどの味方でも、HP1から最大HPまで回復する(999で全回復になる上限の境界)
    [Test]
    public void 全回復の要求_最大HPがFullHealAmountの味方もHP1から最大HPになる()
    {
        var battle = CreateBattle(firstPlayerMaxHp: HpStopperManager.FullHealAmount);
        var player = battle.Players[0];
        Assert.AreEqual(HpStopperManager.FullHealAmount, player.MaxHp, "事前条件: 最大HPがFullHealAmountのはず");
        player.SetCurrentHp(1);

        PlayFullHeal(battle);

        Assert.AreEqual(player.MaxHp, player.CurrentHp.CurrentValue);
    }

    // HPが満タンの味方は、ヒット後も最大HPのまま(超えない)
    [Test]
    public void 全回復の要求_HPが満タンの味方は最大HPのまま()
    {
        var battle = CreateBattle();
        var full = battle.Players[2];
        full.SetCurrentHp(full.MaxHp);

        PlayFullHeal(battle);

        Assert.AreEqual(full.MaxHp, full.CurrentHp.CurrentValue);
    }

    // HPが満タンの味方についても、ヒットの通知(OnHit)には回復量FullHealAmountの回復として流れる(演出で999のポップアップを出すため)
    [Test]
    public void 全回復の要求_満タンの味方もOnHitには回復量FullHealAmountで通知される()
    {
        var battle = CreateBattle();
        var full = battle.Players[2];
        full.SetCurrentHp(full.MaxHp);
        var notified = new List<AbilityHitTargetDamage>();
        using var subscription = battle.AbilityMotionState.OnHit.Subscribe(damages => notified.AddRange(damages));

        PlayFullHeal(battle);

        var hit = notified.Single(td => td.Target == full);
        Assert.IsTrue(hit.IsHeal);
        Assert.AreEqual(HpStopperManager.FullHealAmount, hit.Damage);
    }

    // 戦闘不能(HP0)の味方は、全回復の後もHP0のまま(蘇生しない)
    [Test]
    public void 全回復の要求_戦闘不能の味方はHP0のまま()
    {
        var battle = CreateBattle();
        var dead = battle.Players[1];
        dead.SetCurrentHp(0);

        PlayFullHeal(battle);

        Assert.AreEqual(0, dead.CurrentHp.CurrentValue);
        Assert.IsFalse(dead.IsAlive);
    }

    // 敵のHPは全回復の後も変わらない
    [Test]
    public void 全回復の要求_敵のHPは変わらない()
    {
        var battle = CreateBattle();
        var before = battle.Enemy.CurrentHp.CurrentValue;
        Assert.Less(before, battle.Enemy.MaxHp, "事前条件: 敵のHPは減っているはず(回復したら分かるように)");

        PlayFullHeal(battle);

        Assert.AreEqual(before, battle.Enemy.CurrentHp.CurrentValue);
    }

    // 全回復の要求は回復ヒットしか含まないので、AbilityMotionStateを通っても敵のHPストッパーの解除条件は評価されない
    [Test]
    public void 全回復の要求_敵のHPストッパーの解除条件を評価しない()
    {
        var battle = CreateBattle();

        PlayFullHeal(battle);

        Assert.AreEqual(0, battle.Condition.CallCount);
    }

    // 全回復の要求がAbilityMotionStateを通っても、敵のHPストッパーの解除は予約されない
    [Test]
    public void 全回復の要求_敵のHPストッパーの解除は予約されない()
    {
        var battle = CreateBattle();

        PlayFullHeal(battle);

        Assert.IsFalse(battle.Enemy.HpStopper.HasPendingRelease);
    }

    class FullHealBattle
    {
        public HpStopperManager Manager;
        public AbilityMotionState AbilityMotionState;
        public List<CharacterStatus> Players;
        public CharacterStatus Enemy;
        public IReadOnlyList<CharacterStatus> Characters;
        public StubReleaseCondition Condition;
    }

    // プレイヤー3人(最大HP: firstPlayerMaxHp / 300 / 400、いずれも開始時は満タン)と、HPストッパー(StopHp=50・解除条件は常に満たす)を
    // 持つ敵1体(最大HP500・現在HPはStopHpちょうど)を用意する。
    // useTwoArgConstructorなら既存の2引数コンストラクタで、そうでなければfullHealEffectPrefab付きの3引数コンストラクタでHpStopperManagerを作る
    FullHealBattle CreateBattle(GameObject fullHealEffectPrefab = null, bool useTwoArgConstructor = false, int firstPlayerMaxHp = 200)
    {
        var playerAssets = new[]
        {
            CreatePlayerAsset("Player1", firstPlayerMaxHp),
            CreatePlayerAsset("Player2", 300),
            CreatePlayerAsset("Player3", 400),
        };

        var condition = ScriptableObject.CreateInstance<StubReleaseCondition>();
        condition.Result = true;
        _created.Add(condition);

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.HP = 500;
        enemyAsset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 50, ReleaseConditions = new[] { condition }, ActivationMessage = "発動", ReleaseMessage = "解除" } };
        _created.Add(enemyAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            playerAssets.Select((asset, index) => new PlayerDataPositionPair(asset, index)).ToList(),
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var abilityMotionState = new AbilityMotionState();
        var manager = useTwoArgConstructor
            ? new HpStopperManager(battleMemberManager, abilityMotionState, null, null)
            : new HpStopperManager(battleMemberManager, abilityMotionState, null, fullHealEffectPrefab);

        var players = new[] { "Player1", "Player2", "Player3" }
            .Select(name => battleMemberManager.Characters.First(c => c.Name == name))
            .ToList();
        var enemy = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);
        enemy.SetCurrentHp(50);
        Assert.IsTrue(players.All(p => p.IsAlive && p.Team == CharacterTeam.Player) && enemy.IsAlive, "フィクスチャの前提: プレイヤー3人と敵が生存しているはず");

        return new FullHealBattle
        {
            Manager = manager,
            AbilityMotionState = abilityMotionState,
            Players = players,
            Enemy = enemy,
            Characters = battleMemberManager.Characters,
            Condition = condition,
        };
    }

    PlayerDataAsset CreatePlayerAsset(string name, int maxHp)
    {
        var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        asset.Name = name;
        asset.HP = maxHp;
        _created.Add(asset);
        return asset;
    }

    // 全回復の要求を作ってAbilityMotionStateで再生する(要求 → 1ヒット → 再生終了)
    static void PlayFullHeal(FullHealBattle battle)
    {
        var request = battle.Manager.CreateFullHealRequest();
        Assert.IsTrue(request.HasValue, "事前条件: 生存しているプレイヤーがいるので要求が作られるはず");
        battle.AbilityMotionState.RequestMotion(request.Value);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
    }

    // 呼び出し回数を記録しつつ、戻り値を外部から制御できるテスト用の解除条件
    class StubReleaseCondition : HpStopperReleaseCondition
    {
        public bool Result;
        public int CallCount;

        public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack)
        {
            CallCount++;
            return Result;
        }
    }
}
