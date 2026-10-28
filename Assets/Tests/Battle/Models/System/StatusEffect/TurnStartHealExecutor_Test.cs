using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// 手番のキャラに付いた風の恵みから、手番開始時の回復の要求を作るTurnStartHealExecutorを検証する。
// 根拠: チケット#319 実装方針「期待される挙動 > TurnStartHealExecutor.CreateRequests」
// 前提(実装方針のシグネチャ):
// - TurnStartHealExecutor は static クラスで、IReadOnlyList<AbilityMotionRequest> CreateRequests(CharacterStatus actor, StatusEffectManager statusEffectManager)
// - 要求は AbilityMotionRequest(source.Id, asset.Name, "", [AbilityHit([AbilityHitTargetDamage(actor, amount, isHeal: true)])], AttributeType.None, AttackType.Melee, actor)
// - StatusEffectManager.TryApply(string characterId, StatusEffectDataAsset effect, CharacterStatus source = null)
// フィクスチャは実際のゲームと同じ前提で用意する。BattleMemberManagerから得た実在のキャラ(ID付き・生存)を使い、
// HPは手番のキャラ=100/200、付与者=100/100 にする。
public class TurnStartHealExecutor_Test
{
    const string HealName = "風の恵み";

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

    // 風の恵みが付いていないキャラの手番では、要求を1つも作らない
    [Test]
    public void CreateRequests_風の恵みが無ければ要求を作らない()
    {
        var battle = CreateBattle();

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(0, requests.Count);
    }

    // 風の恵み以外のバフ・デバフは、付与者が記録されていても回復の対象にならない
    [Test]
    public void CreateRequests_風の恵み以外の状態効果は無視する()
    {
        var battle = CreateBattle();
        battle.Manager.TryApply(battle.Actor.Id, CreateOtherBuff("加速"), battle.Healer);
        battle.Manager.TryApply(battle.Actor.Id, CreateOtherDebuff("攻撃力ダウン"), battle.Healer);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(0, requests.Count);
    }

    // HPが減っていて付与者が生存していれば、要求を1つ作る
    [Test]
    public void CreateRequests_HPが減っていれば要求を1つ作る()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(1, requests.Count);
    }

    // 要求の内訳は1ヒット・対象は手番のキャラ1人だけ・回復(IsHeal)・量は付与者のAttack×0.5(Attack=20 → 10)
    [Test]
    public void CreateRequests_内訳は手番のキャラへの回復1件で量は付与者のAttackの半分()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        var request = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager).Single();

        Assert.AreEqual(1, request.Hits.Count);
        var targetDamage = request.Hits[0].TargetDamages.Single();
        Assert.AreSame(battle.Actor, targetDamage.Target);
        Assert.IsTrue(targetDamage.IsHeal);
        Assert.AreEqual(10, targetDamage.Damage);
    }

    // 要求の行為者は付与者のId、アビリティ名は風の恵みの名前(ポップアップに出る名前)、モーションのステート名は空
    [Test]
    public void CreateRequests_行為者は付与者でアビリティ名は風の恵みでステート名は空()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        var request = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager).Single();

        Assert.AreEqual(battle.Healer.Id, request.ActorId);
        Assert.AreEqual(HealName, request.AbilityName);
        Assert.AreEqual(string.Empty, request.MotionStateName);
    }

    // 演出なし: EffectPrefabはnull、Viewが狙う相手(FocusTarget)は手番のキャラ
    [Test]
    public void CreateRequests_演出プレハブは無く狙う相手は手番のキャラ()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        var request = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager).Single();

        Assert.IsNull(request.EffectPrefab);
        Assert.AreSame(battle.Actor, request.FocusTarget);
    }

    // 要求を作っただけではHPは変わらない(回復はNotifyHitの時点で反映される)
    [Test]
    public void CreateRequests_要求を作ってもHPは変わらない()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(100, battle.Actor.CurrentHp.CurrentValue);
    }

    // HPが満タンでも要求を1つ作り、内訳の量は計算値のまま(ユーザー決定)。HPは変わらない
    [Test]
    public void CreateRequests_HPが満タンでも要求を作り量は計算値のまま()
    {
        var battle = CreateBattle();
        battle.Actor.SetCurrentHp(battle.Actor.MaxHp);
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(1, requests.Count);
        Assert.AreEqual(10, requests[0].Hits[0].TargetDamages.Single().Damage);
        Assert.AreEqual(battle.Actor.MaxHp, battle.Actor.CurrentHp.CurrentValue);
    }

    // 手番のキャラ自身が付与者なら、自分のAttackで回復する
    [Test]
    public void CreateRequests_自分が付与者なら自分のAttackで回復する()
    {
        var battle = CreateBattle();
        battle.Actor.Attack = 30f;
        battle.Healer.Attack = 100f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Actor);

        var request = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager).Single();

        Assert.AreEqual(battle.Actor.Id, request.ActorId);
        Assert.AreEqual(15, request.Hits[0].TargetDamages.Single().Damage);
    }

    // 付与者が別の味方なら、手番のキャラのAttackではなく付与者のAttackで回復する
    [Test]
    public void CreateRequests_別の味方が付与者なら付与者のAttackで回復する()
    {
        var battle = CreateBattle();
        battle.Actor.Attack = 100f;
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        var request = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager).Single();

        Assert.AreEqual(10, request.Hits[0].TargetDamages.Single().Damage);
    }

    // 付与後にAttackが変わった場合は、発動時点(変更後)のAttackが使われる
    [Test]
    public void CreateRequests_付与後にAttackが変わったら発動時点の値で回復する()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);
        battle.Healer.Attack = 40f;

        var request = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager).Single();

        Assert.AreEqual(20, request.Hits[0].TargetDamages.Single().Damage);
    }

    // 付与者が戦闘不能でも、そのときのAttackで回復する(Sourceの生死は見ない。D-160と同じ)
    [Test]
    public void CreateRequests_付与者が戦闘不能でも回復する()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);
        battle.Healer.SetCurrentHp(0);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.IsFalse(battle.Healer.IsAlive, "事前条件: 付与者が戦闘不能のはず");
        Assert.AreEqual(1, requests.Count);
        Assert.AreEqual(10, requests[0].Hits[0].TargetDamages.Single().Damage);
    }

    // 付与者が戦闘不能で、付与後にAttackを変えた場合は、変更後の値で回復する
    [Test]
    public void CreateRequests_付与者が戦闘不能でAttackを変えたら変更後の値で回復する()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);
        battle.Healer.SetCurrentHp(0);
        battle.Healer.Attack = 60f;

        var request = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager).Single();

        Assert.AreEqual(30, request.Hits[0].TargetDamages.Single().Damage);
    }

    // 付与者がnull(Source無し)の効果は要求を作らず、警告ログを出す(トラップと同じ)
    [Test]
    public void CreateRequests_付与者がnullなら要求を作らず警告を出す()
    {
        var battle = CreateBattle();
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName));
        LogAssert.Expect(LogType.Warning, new Regex("."));

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(0, requests.Count);
    }

    // Sourceが無くても素早さ上昇は付与時に済んでいるので影響しない(素早さは+10のまま)
    [Test]
    public void CreateRequests_付与者がnullでも素早さ上昇は付与時に済んでいる()
    {
        var battle = CreateBattle();
        var before = battle.Actor.Speed;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName));
        LogAssert.Expect(LogType.Warning, new Regex("."));

        TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(before + 10f, battle.Actor.Speed);
    }

    // 回復量が0以下になる効果(付与者のAttackが0や、0.5が偶数丸めで0になる1、負の値)は、要求を作らない
    [TestCase(0f)]
    [TestCase(1f)]
    [TestCase(-10f)]
    public void CreateRequests_回復量が0以下なら要求を作らない(float healerAttack)
    {
        var battle = CreateBattle();
        battle.Healer.Attack = healerAttack;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(0, requests.Count);
    }

    // 手番のキャラが戦闘不能なら、付与者が生きていても空リスト
    [Test]
    public void CreateRequests_手番のキャラが戦闘不能なら空()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);
        battle.Actor.SetCurrentHp(0);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.IsFalse(battle.Actor.IsAlive, "事前条件: 手番のキャラが戦闘不能のはず");
        Assert.AreEqual(0, requests.Count);
    }

    // 手番のキャラ以外に付いている風の恵みは、その手番では発動しない
    [Test]
    public void CreateRequests_他のキャラに付いた風の恵みは発動しない()
    {
        var battle = CreateBattle();
        battle.Actor.Attack = 20f;
        battle.Manager.TryApply(battle.Healer.Id, CreateHealBuff(HealName), battle.Actor);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(0, requests.Count);
    }

    // 同名の再付与は上書きで1件のまま。回復は1回で、新しい付与者のAttackが使われる
    [Test]
    public void CreateRequests_同名の再付与は上書きされ新しい付与者のAttackで1回だけ回復する()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Actor.Attack = 60f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Actor);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(1, requests.Count);
        Assert.AreEqual(battle.Actor.Id, requests[0].ActorId);
        Assert.AreEqual(30, requests[0].Hits[0].TargetDamages.Single().Damage);
    }

    // 同名の再付与をしても、素早さは二重に加算されない(OnRemoved→OnAppliedで+10のまま)
    [Test]
    public void TryApply_同名の再付与でも素早さは二重に加算されない()
    {
        var battle = CreateBattle();
        var before = battle.Actor.Speed;

        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        Assert.AreEqual(before + 10f, battle.Actor.Speed);
    }

    // 名前の違う風の恵み系の効果が2つ付いていれば、他の効果を挟んでいても付いた順(AppliedOrder順)に効果ごとの要求が並ぶ
    [Test]
    public void CreateRequests_複数の効果は付いた順に効果ごとの要求を作る()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Actor.Attack = 60f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff("風の恵みA"), battle.Healer);
        battle.Manager.TryApply(battle.Actor.Id, CreateOtherBuff("加速"), battle.Healer);
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff("風の恵みB"), battle.Actor);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        CollectionAssert.AreEqual(new[] { "風の恵みA", "風の恵みB" }, requests.Select(r => r.AbilityName).ToArray());
        CollectionAssert.AreEqual(new[] { 10, 30 }, requests.Select(r => r.Hits[0].TargetDamages.Single().Damage).ToArray());
    }

    // 要求を作っても(発動しても)持続ターンは減らない
    [Test]
    public void CreateRequests_発動しても持続ターンは減らない()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);

        TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(4, battle.Manager.GetActiveEffects(battle.Actor.Id).Single().RemainingTurns);
    }

    // 持続4ターンの風の恵みは、手番が3回終わった後(残り1ターン)でもまだ回復する(4回の手番で4回回復する)
    [Test]
    public void CreateRequests_持続ターンが残っている間は回復する()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);
        battle.TurnManager.EndTurn(battle.Actor);
        battle.TurnManager.EndTurn(battle.Actor);
        battle.TurnManager.EndTurn(battle.Actor);

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(1, requests.Count);
    }

    // 持続4ターンの風の恵みは、手番が4回終わると切れて回復しなくなり、素早さも元に戻る(5回目は回復しない)
    [Test]
    public void CreateRequests_持続ターンが切れたら回復せず素早さも元に戻る()
    {
        var battle = CreateBattle();
        battle.Healer.Attack = 20f;
        var before = battle.Actor.Speed;
        battle.Manager.TryApply(battle.Actor.Id, CreateHealBuff(HealName), battle.Healer);
        for (var i = 0; i < 4; i++)
        {
            battle.TurnManager.EndTurn(battle.Actor);
        }

        var requests = TurnStartHealExecutor.CreateRequests(battle.Actor, battle.Manager);

        Assert.AreEqual(0, requests.Count);
        Assert.AreEqual(before, battle.Actor.Speed);
    }

    class HealBattle
    {
        public StatusEffectManager Manager;
        public TurnManager TurnManager;
        public CharacterStatus Actor;  // 手番のキャラ(プレイヤー。HP100/200)
        public CharacterStatus Healer; // 風の恵みを付けるキャラ(同じ陣営の別のプレイヤー。HP100/100)
    }

    // 手番のプレイヤー(HP200のうち100)、付与者役の別のプレイヤー(HP100)、敵1体を用意する。全員BattleMemberManagerから得た実在のキャラ。
    // 全員のAttackは0にそろえてあり、各テストが必要なキャラのAttackだけを設定する
    HealBattle CreateBattle()
    {
        var actorAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        actorAsset.Name = "Actor";
        actorAsset.Speed = 10f;
        actorAsset.HP = 200;
        EnsureId(actorAsset);
        _created.Add(actorAsset);

        var healerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        healerAsset.Name = "Healer";
        healerAsset.Speed = 10f;
        healerAsset.HP = 100;
        EnsureId(healerAsset);
        _created.Add(healerAsset);

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 10f;
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        _created.Add(enemyAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(actorAsset, 0), new PlayerDataPositionPair(healerAsset, 1) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new StatusEffectManager(turnManager, battleMemberManager);

        var actor = battleMemberManager.Characters.First(c => c.Name == "Actor");
        var healer = battleMemberManager.Characters.First(c => c.Name == "Healer");
        foreach (var character in battleMemberManager.Characters)
        {
            character.Attack = 0f;
        }
        actor.SetCurrentHp(100);
        healer.SetCurrentHp(100);
        Assert.IsTrue(actor.IsAlive && healer.IsAlive, "フィクスチャの前提: 手番のキャラも付与者も生存しているはず");

        return new HealBattle { Manager = manager, TurnManager = turnManager, Actor = actor, Healer = healer };
    }

    // 持続4ターン・枠なしの風の恵み(倍率0.5・素早さ+10は既定値)
    TurnStartHealBuffDataAsset CreateHealBuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<TurnStartHealBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 4;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    BuffDataAsset CreateOtherBuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateOtherDebuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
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
