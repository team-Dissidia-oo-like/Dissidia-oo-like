using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

// HPストッパーを持つ敵1体とプレイヤー1体の戦闘を、BattleMemberManager・StatusEffectManager・AbilityMotionState・
// HpStopperManagerまで本物で組み立てるテスト用の土台。段の生成はBattleMemberManagerに任せ、HpStopperのコンストラクタには触れない。
// 設計書に書かれていない以下を前提にしている(実装時にずれていたらここを合わせる):
// - HpStopperSetting は解除条件の配列 HpStopperReleaseCondition[] ReleaseConditions と、止まっている間の防御力倍率 float DefenseMultiplier を持つ
//   (D-283・D-284。倍率は素の防御力に掛ける値で、2なら防御力2倍)
// - HpStopperManager のコンストラクタは
//   new HpStopperManager(BattleMemberManager, AbilityMotionState, StatusEffectManager, GameObject fullHealEffectPrefab = null)
//   (攻撃者・持ち主の状態効果のビューを StatusEffectManager.GetBuffState から取るため)
// - 攻撃者は AbilityMotionRequest.ActorId のキャラ(トラップでも置いたキャラのIdが入る既存の作り)
sealed class HpStopperBattleFixture : IDisposable
{
    readonly List<Object> _created = new();

    public BattleMemberManager Members { get; private set; }
    public AbilityMotionState Motion { get; private set; }
    public StatusEffectManager Effects { get; private set; }
    public HpStopperManager Manager { get; private set; }
    public CharacterStatus Enemy { get; private set; }
    public CharacterStatus Player { get; private set; }

    // 1段ぶんの設定を作る。defenseMultiplierを省略した段は、倍率の既定値のまま(止まっている間も防御力を変えない段)
    public static HpStopperSetting Stage(int stopHp, params HpStopperReleaseCondition[] conditions) =>
        new HpStopperSetting { StopHp = stopHp, ReleaseConditions = conditions, ActivationMessage = $"{stopHp}発動", ReleaseMessage = $"{stopHp}解除" };

    public static HpStopperSetting Stage(int stopHp, float defenseMultiplier, params HpStopperReleaseCondition[] conditions)
    {
        var stage = Stage(stopHp, conditions);
        stage.DefenseMultiplier = defenseMultiplier;
        return stage;
    }

    // 呼ばれたときの攻撃の情報を記録し、戻り値を外から決められる解除条件
    public RecordingReleaseCondition CreateRecorder(bool result)
    {
        var condition = ScriptableObject.CreateInstance<RecordingReleaseCondition>();
        condition.Result = result;
        _created.Add(condition);
        return condition;
    }

    // 段の設定を持つ敵(HP・防御力を指定)と、プレイヤー1体で戦闘を組み立てる
    public void Build(int enemyHp, float enemyDefense, params HpStopperSetting[] stages)
    {
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.HP = enemyHp;
        enemyAsset.Defense = enemyDefense;
        enemyAsset.Speed = 10f;
        enemyAsset.HpStoppers = stages.ToList();
        EnsureId(enemyAsset);
        _created.Add(enemyAsset);

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.HP = 100;
        playerAsset.Speed = 10f;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        Members = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(Members, new TurnOrderCalculator());
        Effects = new StatusEffectManager(turnManager, Members);
        Motion = new AbilityMotionState();
        Manager = new HpStopperManager(Members, Motion, Effects);
        Enemy = Members.Characters.First(c => c.Team == CharacterTeam.Enemy);
        Player = Members.Characters.First(c => c.Team == CharacterTeam.Player);
    }

    // プレイヤーが敵へ1回の攻撃(1つの技のモーション)を行う。要求→各ヒットのHP反映→モーション終了まで進める。
    // hitDamagesの1要素が1ヒットぶんの敵へのダメージ
    public void PlayerAttacksEnemy(AttributeType attribute, AttackType attackType, params int[] hitDamages) =>
        Play(new AbilityMotionRequest(Player.Id, "攻撃", "motion",
            hitDamages.Select(d => new AbilityHit(new[] { new AbilityHitTargetDamage(Enemy, d) })).ToList(),
            attribute, attackType));

    // 追加効果(AbilityMotionRequest.AdditionalEffect)を持つ攻撃を行う。追加効果は再生終了時に発動する(クリップに追加効果のイベントが無い場合と同じ)
    public void PlayerAttacksEnemyWithAdditionalEffect(AttributeType attribute, AttackType attackType, Action additionalEffect, params int[] hitDamages) =>
        Play(PlayerAttackRequest(attribute, attackType, additionalEffect, hitDamages));

    // プレイヤーが敵へ攻撃する要求を作る(要求を出す・ヒットを反映するのは呼び出し側。途中で追加効果を発動させたいとき用)
    public AbilityMotionRequest PlayerAttackRequest(AttributeType attribute, AttackType attackType, Action additionalEffect, params int[] hitDamages) =>
        new AbilityMotionRequest(Player.Id, "攻撃", "motion",
            hitDamages.Select(d => new AbilityHit(new[] { new AbilityHitTargetDamage(Enemy, d) })).ToList(),
            attribute, attackType, additionalEffect: additionalEffect);

    // 任意の要求を出し、全ヒットを反映してモーションを終える
    public void Play(AbilityMotionRequest request)
    {
        Motion.RequestMotion(request);
        foreach (var _ in request.Hits) Motion.NotifyHit();
        Motion.NotifyMotionFinished();
    }

    // 状態効果のアセットにIdを振って返す(StatusEffectManagerはIdで効果を見分けるため)
    public T CreateEffect<T>(string name) where T : StatusEffectDataAsset
    {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.Name = name;
        asset.DurationTurns = 3;
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
        _created.Add(asset);
        return asset;
    }

    public void Dispose()
    {
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // OnValidateはCreateInstanceでは呼ばれずIdが空のままになるため、明示的に呼んでIdを振る
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}

// 呼び出し回数と、呼ばれた時点の攻撃の情報(状態効果は呼ばれた時点の値の写し)を記録する、テスト用の解除条件
class RecordingReleaseCondition : HpStopperReleaseCondition
{
    public bool Result;
    public int CallCount;
    public HpStopperAttackInfo LastAttack;
    public string WatchedDebuffId; // 攻撃者に付いているかを記録するデバフのId
    public bool LastAttackerHadWatchedDebuff;
    public int LastOwnerBuffCount;
    public int LastAttackerDebuffCount;
    // 呼ばれた順の記録(1回の攻撃で2回評価されるときに、1回目と2回目を見比べるため)
    public readonly List<HpStopperAttackInfo> Attacks = new();
    public readonly List<bool> AttackerHadWatchedDebuffHistory = new();
    public readonly List<int> OwnerBuffCountHistory = new();

    public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack)
    {
        CallCount++;
        LastAttack = attack;
        LastAttackerHadWatchedDebuff = WatchedDebuffId != null && attack.AttackerBuffState.HasDebuff(WatchedDebuffId);
        LastOwnerBuffCount = attack.OwnerBuffState.BuffCount;
        LastAttackerDebuffCount = attack.AttackerBuffState.DebuffCount;
        Attacks.Add(attack);
        AttackerHadWatchedDebuffHistory.Add(LastAttackerHadWatchedDebuff);
        OwnerBuffCountHistory.Add(LastOwnerBuffCount);
        return Result;
    }
}
