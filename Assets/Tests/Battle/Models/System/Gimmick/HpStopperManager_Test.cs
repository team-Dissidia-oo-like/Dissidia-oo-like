using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// HpStopperManagerは、AbilityMotionState.OnMotionRequestedの発火(被弾)をトリガーに各対象のHpStopperへ
// 解除予約を試み、BattleLoopから呼ばれるCommitPendingReleasesで予約を確定させてメッセージを集める。
// 解除条件そのものの判定結果は呼び出し回数・引数を記録できるStub実装で制御し、
// HpStopperManagerが「どの対象に対し何回・どのタイミングで」評価を駆動するかを検証する。
public class HpStopperManager_Test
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

    // HpStopperを持つ対象が攻撃を受け、解除条件を満たす場合は予約(HasPendingRelease)が立つ
    [Test]
    public void OnMotionRequested_解除条件を満たす対象は予約される()
    {
        var (manager, abilityMotionState, target, condition) = CreateSingleEnemyContext(shouldRelease: true);

        RequestSingleHit(abilityMotionState, target);

        Assert.IsTrue(target.HpStopper.HasPendingRelease);
        Assert.IsFalse(target.HpStopper.IsReleased, "この時点では予約のみで、まだ確定はしていないはず");
    }

    // 解除条件を満たさない場合は予約されない
    [Test]
    public void OnMotionRequested_解除条件を満たさない対象は予約されない()
    {
        var (manager, abilityMotionState, target, condition) = CreateSingleEnemyContext(shouldRelease: false);

        RequestSingleHit(abilityMotionState, target);

        Assert.IsFalse(target.HpStopper.HasPendingRelease);
    }

    // HpStopperを持たない対象が攻撃を受けても、null条件分岐により例外を投げない
    [Test]
    public void OnMotionRequested_HpStopperを持たない対象には何もせず例外を投げない()
    {
        var battleMemberManager = CreateBattleMemberManager(hasStopper: false, out var target, out _);
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);

        Assert.DoesNotThrow(() => RequestSingleHit(abilityMotionState, target));
    }

    // 回復のみのモーション要求(チケット#317)では、対象のストッパーの解除条件を評価しない
    [Test]
    public void OnMotionRequested_回復ヒットだけの要求では解除条件を評価しない()
    {
        var (manager, abilityMotionState, target, condition) = CreateSingleEnemyContext(shouldRelease: true);

        abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 1, isHeal: true) }),
        }, AttributeType.Fire, AttackType.Melee));

        Assert.AreEqual(0, condition.CallCount);
    }

    // 回復のみのモーション要求では、解除条件を満たす状態でも予約が立たない
    [Test]
    public void OnMotionRequested_回復ヒットだけの要求では予約が立たない()
    {
        var (manager, abilityMotionState, target, condition) = CreateSingleEnemyContext(shouldRelease: true);

        abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 1, isHeal: true) }),
        }, AttributeType.Fire, AttackType.Melee));

        Assert.IsFalse(target.HpStopper.HasPendingRelease);
    }

    // 同じ対象への回復ヒットとダメージヒットが同じ要求にあるときは、ダメージぶんとして評価は1回だけ行われる
    [Test]
    public void OnMotionRequested_回復ヒットとダメージヒットが混在する対象はダメージとして1回だけ評価される()
    {
        var (manager, abilityMotionState, target, condition) = CreateSingleEnemyContext(shouldRelease: true);

        abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 1, isHeal: true) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 1) }),
        }, AttributeType.Fire, AttackType.Melee));

        Assert.AreEqual(1, condition.CallCount);
    }

    // 同じモーション内で同じ対象へ複数ヒットしても(全体攻撃の多段ヒット等)、
    // OnMotionRequestedのDistinctにより解除条件の評価は1回だけになる
    [Test]
    public void OnMotionRequested_同一対象への複数ヒットでも評価は1回だけ()
    {
        var (manager, abilityMotionState, target, condition) = CreateSingleEnemyContext(shouldRelease: true);

        var request = new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 1) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 1) }),
        }, AttributeType.Fire, AttackType.Melee);
        abilityMotionState.RequestMotion(request);

        Assert.AreEqual(1, condition.CallCount);
    }

    // 対象に含まれていないキャラクターのHpStopperには影響しない
    [Test]
    public void OnMotionRequested_対象外のキャラクターには影響しない()
    {
        var enemy1Asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy1Asset.Name = "Enemy1";
        var condition1 = CreateStub(true);
        enemy1Asset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 1, ReleaseConditions = new[] { condition1 }, ReleaseMessage = "1" } };
        _created.Add(enemy1Asset);

        var enemy2Asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy2Asset.Name = "Enemy2";
        var condition2 = CreateStub(true);
        enemy2Asset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 1, ReleaseConditions = new[] { condition2 }, ReleaseMessage = "2" } };
        _created.Add(enemy2Asset);

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        _created.Add(player);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy1Asset, 0), new EnemyDataPositionPair(enemy2Asset, 1) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);

        var enemy1 = battleMemberManager.Characters.First(c => c.Name == "Enemy1");
        var enemy2 = battleMemberManager.Characters.First(c => c.Name == "Enemy2");

        RequestSingleHit(abilityMotionState, enemy1);

        Assert.IsTrue(enemy1.HpStopper.HasPendingRelease);
        Assert.IsFalse(enemy2.HpStopper.HasPendingRelease, "攻撃対象に含まれていない敵は予約されないはず");
        Assert.AreEqual(0, condition2.CallCount);
    }

    // 予約済みの解除をCommitPendingReleasesで確定させると、ReleaseMessageが返りIsReleasedがtrueになる
    [Test]
    public void CommitPendingReleases_予約された解除を確定しメッセージを返す()
    {
        var (manager, abilityMotionState, target, condition) = CreateSingleEnemyContext(shouldRelease: true, releaseMessage: "解除された！");
        RequestSingleHit(abilityMotionState, target);
        var stopper = target.HpStopper; // 1段構成のため、確定後はCharacterStatus.HpStopperが次の段(無し=null)へ差し替わる。確定前に保持しておく

        var messages = manager.CommitPendingReleases();

        CollectionAssert.AreEqual(new[] { "解除された！" }, messages);
        Assert.IsTrue(stopper.IsReleased);
    }

    // 予約が無い場合は空リストを返す
    [Test]
    public void CommitPendingReleases_予約が無ければ空リストを返す()
    {
        var (manager, _, _, _) = CreateSingleEnemyContext(shouldRelease: false);

        var messages = manager.CommitPendingReleases();

        Assert.IsEmpty(messages);
    }

    // 複数体が同時に解除条件を満たした場合、両方のReleaseMessageが返る
    [Test]
    public void CommitPendingReleases_複数体同時解除で全員分のメッセージを返す()
    {
        var enemy1Asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy1Asset.Name = "Enemy1";
        enemy1Asset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 1, ReleaseConditions = new[] { CreateStub(true) }, ReleaseMessage = "1体目解除" } };
        _created.Add(enemy1Asset);

        var enemy2Asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy2Asset.Name = "Enemy2";
        enemy2Asset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 1, ReleaseConditions = new[] { CreateStub(true) }, ReleaseMessage = "2体目解除" } };
        _created.Add(enemy2Asset);

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        _created.Add(player);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy1Asset, 0), new EnemyDataPositionPair(enemy2Asset, 1) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);

        var enemy1 = battleMemberManager.Characters.First(c => c.Name == "Enemy1");
        var enemy2 = battleMemberManager.Characters.First(c => c.Name == "Enemy2");

        var request = new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(enemy1, 1), new AbilityHitTargetDamage(enemy2, 1) }),
        }, AttributeType.Fire, AttackType.Melee);
        abilityMotionState.RequestMotion(request);

        var messages = manager.CommitPendingReleases();

        CollectionAssert.AreEquivalent(new[] { "1体目解除", "2体目解除" }, messages);
    }

    // 一度確定させた後にもう一度CommitPendingReleasesを呼んでも、空リストを返す(冪等性)
    [Test]
    public void CommitPendingReleases_確定後の再呼び出しは空リストを返す()
    {
        var (manager, abilityMotionState, target, condition) = CreateSingleEnemyContext(shouldRelease: true);
        RequestSingleHit(abilityMotionState, target);
        manager.CommitPendingReleases();

        var secondMessages = manager.CommitPendingReleases();

        Assert.IsEmpty(secondMessages);
    }

    // HpStopperを持たないキャラクターが混在していても、CommitPendingReleasesは例外を投げない
    [Test]
    public void CommitPendingReleases_HpStopperを持たないキャラクターが混在しても例外を投げない()
    {
        var battleMemberManager = CreateBattleMemberManager(hasStopper: false, out _, out _);
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);

        Assert.DoesNotThrow(() => manager.CommitPendingReleases());
    }

    // 発動直後にCollectActivationMessagesを呼ぶと、該当のActivationMessageを返す
    [Test]
    public void CollectActivationMessages_発動直後は該当のActivationMessageを返す()
    {
        var battleMemberManager = CreateBattleMemberManager(hasStopper: true, out var target, out _, CreateStub(false), activationMessage: "発動した！");
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);
        target.HpStopper.TryActivate();

        var messages = manager.CollectActivationMessages();

        CollectionAssert.AreEqual(new[] { "発動した！" }, messages);
    }

    // 一度収集した後に再度CollectActivationMessagesを呼ぶと、既に通知済み(消費済み)のため空リストを返す(冪等性)
    [Test]
    public void CollectActivationMessages_再度呼ぶと空リストを返す()
    {
        var battleMemberManager = CreateBattleMemberManager(hasStopper: true, out var target, out _, CreateStub(false), activationMessage: "発動した！");
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);
        target.HpStopper.TryActivate();
        manager.CollectActivationMessages();

        var secondMessages = manager.CollectActivationMessages();

        Assert.IsEmpty(secondMessages);
    }

    // 発動していない場合は空リストを返す
    [Test]
    public void CollectActivationMessages_発動していなければ空リストを返す()
    {
        var (manager, _, _, _) = CreateSingleEnemyContext(shouldRelease: false);

        var messages = manager.CollectActivationMessages();

        Assert.IsEmpty(messages);
    }

    // 複数体が同時に発動した場合、両方のActivationMessageを返す
    [Test]
    public void CollectActivationMessages_複数体同時発動で全員分のメッセージを返す()
    {
        var enemy1Asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy1Asset.Name = "Enemy1";
        enemy1Asset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 1, ReleaseConditions = new[] { CreateStub(false) }, ActivationMessage = "1体目発動" } };
        _created.Add(enemy1Asset);

        var enemy2Asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy2Asset.Name = "Enemy2";
        enemy2Asset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 1, ReleaseConditions = new[] { CreateStub(false) }, ActivationMessage = "2体目発動" } };
        _created.Add(enemy2Asset);

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        _created.Add(player);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy1Asset, 0), new EnemyDataPositionPair(enemy2Asset, 1) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);

        var enemy1 = battleMemberManager.Characters.First(c => c.Name == "Enemy1");
        var enemy2 = battleMemberManager.Characters.First(c => c.Name == "Enemy2");
        enemy1.HpStopper.TryActivate();
        enemy2.HpStopper.TryActivate();

        var messages = manager.CollectActivationMessages();

        CollectionAssert.AreEquivalent(new[] { "1体目発動", "2体目発動" }, messages);
    }

    // HpStopperを持たないキャラクターが混在していても、CollectActivationMessagesは例外を投げない
    [Test]
    public void CollectActivationMessages_HpStopperを持たないキャラクターが混在しても例外を投げない()
    {
        var battleMemberManager = CreateBattleMemberManager(hasStopper: false, out _, out _);
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);

        Assert.DoesNotThrow(() => manager.CollectActivationMessages());
    }

    (HpStopperManager manager, AbilityMotionState abilityMotionState, CharacterStatus target, StubReleaseCondition condition)
        CreateSingleEnemyContext(bool shouldRelease, string releaseMessage = "msg")
    {
        var condition = CreateStub(shouldRelease);
        var battleMemberManager = CreateBattleMemberManager(hasStopper: true, out var target, out _, condition, releaseMessage);
        var abilityMotionState = new AbilityMotionState();
        var manager = new HpStopperManager(battleMemberManager, abilityMotionState, null, null);
        return (manager, abilityMotionState, target, condition);
    }

    BattleMemberManager CreateBattleMemberManager(bool hasStopper, out CharacterStatus target, out CharacterStatus player, StubReleaseCondition condition = null, string releaseMessage = "msg", string activationMessage = "発動")
    {
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        if (hasStopper)
        {
            enemyAsset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 1, ReleaseConditions = new[] { condition }, ReleaseMessage = releaseMessage, ActivationMessage = activationMessage } };
        }
        _created.Add(enemyAsset);

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        _created.Add(playerAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        target = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);
        player = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        return battleMemberManager;
    }

    StubReleaseCondition CreateStub(bool result)
    {
        var stub = ScriptableObject.CreateInstance<StubReleaseCondition>();
        stub.Result = result;
        _created.Add(stub);
        return stub;
    }

    static void RequestSingleHit(AbilityMotionState abilityMotionState, CharacterStatus target)
    {
        var request = new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 1) }),
        }, AttributeType.Fire, AttackType.Melee);
        abilityMotionState.RequestMotion(request);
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
