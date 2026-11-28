using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// モーションに追加効果(AbilityMotionRequest.AdditionalEffect。例: ミラージュスワップのバフ・デバフの入れ替え)があるとき、
// HpStopperManagerが追加効果の発動直後に同じ攻撃をもう一度評価することを検証する。
// 根拠: Notionチケット#412 本文「検証フィードバックによる仕様の追加(2026-11-28)」
//   - 解除条件は、これまでどおりモーションの要求が出た時点で一度評価する
//   - 追加効果がある場合、追加効果が発動した直後に同じ攻撃をもう一度評価する。攻撃者・持ち主の状態効果は発動後のものを見る
//   - もう一度の評価では、合計ダメージ・ヒット数・属性ごとの累計ヒット数は要求時点と同じ値を使う(累計を二重に足さない)
//   - もう一度評価するのは要求時点で評価した対象だけ。要求時点で既に予約されていれば何もしない(予約は取り消さない)
//   - 追加効果が無いモーションは、これまでどおり要求時点の1回だけ
// 追加効果を発動させる経路は2つある(NotifyAdditionalEffect、無ければ再生終了時)。fixtureのPlayは再生終了時に発動させる。
// 組み立ての前提は HpStopperBattleFixture の冒頭コメントを参照。
// 敵はHP1000・止まるHP500。600の一撃で止まる(この一撃の評価はまだ止まる前なので行われない)
public class HpStopperManager_AdditionalEffect_Test
{
    HpStopperBattleFixture _f;
    RecordingReleaseCondition _recorder;
    readonly List<Object> _created = new();

    [SetUp]
    public void SetUp()
    {
        _f = new HpStopperBattleFixture();
        _recorder = _f.CreateRecorder(false);
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _recorder));
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    void ActivateStopper() => _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);

    // ミラージュスワップ相当の追加効果: 味方(プレイヤー)のデバフを敵へ、敵のバフを味方へ移す
    void Swap() => _f.Effects.ExchangeTeamEffects(new[] { _f.Player.Id }, new[] { _f.Enemy.Id });

    // ---- 評価の回数 ----

    // 追加効果があるモーションでは、要求時点と追加効果の発動直後の2回評価する
    [Test]
    public void 追加効果があるモーションでは2回評価する()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => { }, 10);

        Assert.AreEqual(2, _recorder.CallCount);
    }

    // 追加効果が無いモーションでは、これまでどおり要求時点の1回だけ評価する
    [Test]
    public void 追加効果が無いモーションでは1回だけ評価する()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);

        Assert.AreEqual(1, _recorder.CallCount);
    }

    // 要求時点の評価はこれまでどおり要求が出た時点で行う(追加効果の発動を待たない)
    [Test]
    public void 要求時点で1回目の評価を行う()
    {
        ActivateStopper();

        _f.Motion.RequestMotion(_f.PlayerAttackRequest(AttributeType.None, AttackType.Melee, () => { }, 10));

        Assert.AreEqual(1, _recorder.CallCount);
    }

    // もう一度の評価は追加効果が発動した直後に行う: NotifyAdditionalEffectで発動した時点で(ヒットの反映や再生終了を待たずに)2回目が済んでいる
    [Test]
    public void NotifyAdditionalEffect_で発動した直後に2回目の評価を行う()
    {
        ActivateStopper();
        _f.Motion.RequestMotion(_f.PlayerAttackRequest(AttributeType.None, AttackType.Melee, () => { }, 10));

        _f.Motion.NotifyAdditionalEffect();

        Assert.AreEqual(2, _recorder.CallCount);
    }

    // NotifyAdditionalEffectで発動した後に再生が終わっても、3回目の評価はしない(追加効果は1回だけ発動するため)
    [Test]
    public void NotifyAdditionalEffect_で発動した後に再生が終わっても評価は2回だけ()
    {
        ActivateStopper();
        _f.Motion.RequestMotion(_f.PlayerAttackRequest(AttributeType.None, AttackType.Melee, () => { }, 10));

        _f.Motion.NotifyAdditionalEffect();
        _f.Motion.NotifyHit();
        _f.Motion.NotifyMotionFinished();

        Assert.AreEqual(2, _recorder.CallCount);
    }

    // 追加効果のあるモーションの後に追加効果の無いモーションが来ても、後のモーションは1回だけ評価する(2+1で3回)
    [Test]
    public void 追加効果のあるモーションの後の追加効果の無いモーションは1回だけ評価する()
    {
        ActivateStopper();
        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => { }, 10);

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);

        Assert.AreEqual(3, _recorder.CallCount);
    }

    // ---- もう一度の評価で見る状態効果 ----

    // 2回目の評価では、攻撃者の状態効果は追加効果が発動した後のものを見る(入れ替えで敵へ移った粘性オイルは攻撃者に無い)
    [Test]
    public void 二回目の評価では攻撃者の状態効果は追加効果の発動後のものを見る()
    {
        ActivateStopper();
        var oil = _f.CreateEffect<DebuffDataAsset>("粘性オイル");
        _f.Effects.TryApply(_f.Player.Id, oil);
        _recorder.WatchedDebuffId = oil.Id;

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, Swap, 10);

        Assert.IsFalse(_recorder.AttackerHadWatchedDebuffHistory[1]);
    }

    // 1回目(要求時点)の評価では、攻撃者の状態効果は追加効果が発動する前のものを見る(粘性オイルがまだ攻撃者に付いている)
    [Test]
    public void 一回目の評価では攻撃者の状態効果は追加効果の発動前のものを見る()
    {
        ActivateStopper();
        var oil = _f.CreateEffect<DebuffDataAsset>("粘性オイル");
        _f.Effects.TryApply(_f.Player.Id, oil);
        _recorder.WatchedDebuffId = oil.Id;

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, Swap, 10);

        Assert.IsTrue(_recorder.AttackerHadWatchedDebuffHistory[0]);
    }

    // 2回目の評価では、持ち主の状態効果も追加効果が発動した後のものを見る(入れ替えで敵のバフが味方へ移り、持ち主のバフは0)
    [Test]
    public void 二回目の評価では持ち主の状態効果は追加効果の発動後のものを見る()
    {
        ActivateStopper();
        _f.Effects.TryApply(_f.Enemy.Id, _f.CreateEffect<BuffDataAsset>("追い風"));

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.Wind, AttackType.Magic, Swap, 10);

        Assert.AreEqual(1, _recorder.OwnerBuffCountHistory[0], "前提: 要求時点で持ち主に追い風が1つ付いていない");
        Assert.AreEqual(0, _recorder.OwnerBuffCountHistory[1]);
    }

    // ---- もう一度の評価で使う攻撃の値 ----

    // 2回目の評価の合計ダメージは要求時点と同じ値
    [Test]
    public void 二回目の評価の合計ダメージは要求時点と同じ()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => { }, 70, 80, 60);

        Assert.AreEqual(_recorder.Attacks[0].TotalDamage, _recorder.Attacks[1].TotalDamage);
    }

    // 2回目の評価のヒット数は要求時点と同じ値
    [Test]
    public void 二回目の評価のヒット数は要求時点と同じ()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => { }, 70, 80, 60);

        Assert.AreEqual(3, _recorder.Attacks[1].HitCount);
    }

    // 2回目の評価の属性ごとの累計ヒット数は要求時点と同じ値(この攻撃の分を二重に足さない。水2ヒットなら2回とも2)
    [Test]
    public void 二回目の評価の累計ヒット数は要求時点と同じで二重に足さない()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.Water, AttackType.Melee, () => { }, 10, 10);

        Assert.AreEqual(2, _recorder.Attacks[0].CumulativeAttributeHitCount, "前提: 要求時点の累計が2でない");
        Assert.AreEqual(2, _recorder.Attacks[1].CumulativeAttributeHitCount);
    }

    // もう一度の評価は累計を進めない: 追加効果のある水2ヒットの後の水1ヒットの評価には、2+1=3が載る(二重に足すと5になる)
    [Test]
    public void もう一度の評価は累計を進めず次の攻撃の累計に影響しない()
    {
        ActivateStopper();
        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.Water, AttackType.Melee, () => { }, 10, 10);

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        Assert.AreEqual(3, _recorder.LastAttack.CumulativeAttributeHitCount);
    }

    // 2回目の評価は同じ攻撃なので、属性・攻撃タイプも要求時点と同じ
    [Test]
    public void 二回目の評価の属性と攻撃タイプは要求時点と同じ()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.Thunder, AttackType.Ranged, () => { }, 10);

        Assert.AreEqual(AttributeType.Thunder, _recorder.Attacks[1].Attribute);
        Assert.AreEqual(AttackType.Ranged, _recorder.Attacks[1].AttackType);
    }

    // ---- もう一度評価する対象 ----

    // 要求時点でまだ止まっていなかった敵は、そのモーションのヒットで止まっても、追加効果の後に評価しない(要求時点で評価していないため)
    [Test]
    public void 要求時点で止まっていなかった敵は追加効果の後も評価しない()
    {
        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => { }, 600);

        Assert.AreEqual(500, _f.Enemy.CurrentHp.CurrentValue, "前提: このモーションで止まっていない");
        Assert.AreEqual(0, _recorder.CallCount);
    }

    // 止まっている敵でも、そのモーションで攻撃を受けていなければ(味方だけが対象の技)、追加効果の後に評価しない
    [Test]
    public void 攻撃を受けていない敵は追加効果の後も評価しない()
    {
        ActivateStopper();

        _f.Play(new AbilityMotionRequest(_f.Player.Id, "味方への技", "motion",
            new[] { new AbilityHit(new[] { new AbilityHitTargetDamage(_f.Player, 10, isHeal: true) }) },
            AttributeType.None, AttackType.Magic, additionalEffect: () => { }));

        Assert.AreEqual(0, _recorder.CallCount);
    }

    // 止まっている敵が回復のヒットだけを受けたモーションでも、追加効果の後に評価しない(回復は評価の対象に入らないため)
    [Test]
    public void 回復のヒットだけを受けた敵は追加効果の後も評価しない()
    {
        ActivateStopper();

        _f.Play(new AbilityMotionRequest(_f.Player.Id, "回復", "motion",
            new[] { new AbilityHit(new[] { new AbilityHitTargetDamage(_f.Enemy, 10, isHeal: true) }) },
            AttributeType.None, AttackType.Magic, additionalEffect: () => { }));

        Assert.AreEqual(0, _recorder.CallCount);
    }

    // 要求時点で既に解除が予約されていれば、追加効果の後は何もしない(評価しない)
    [Test]
    public void 要求時点で予約済みなら追加効果の後に評価しない()
    {
        ActivateStopper();
        _recorder.Result = true;

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => { }, 10);

        Assert.AreEqual(1, _recorder.CallCount);
    }

    // 要求時点で予約した解除は、追加効果の後に条件を満たさなくなっても取り消さない(確定させると解除される)
    [Test]
    public void 要求時点の予約は追加効果の後も取り消さない()
    {
        ActivateStopper();
        _recorder.Result = true;

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => _recorder.Result = false, 10);

        CollectionAssert.AreEqual(new[] { "500解除" }, _f.Manager.CommitPendingReleases());
    }

    // ---- 解除の予約 ----

    // 要求時点では満たさなかった条件を、追加効果の後の評価で満たせば解除を予約する(確定させると解除される)
    [Test]
    public void 追加効果の後の評価で条件を満たせば解除を予約する()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => _recorder.Result = true, 10);

        CollectionAssert.AreEqual(new[] { "500解除" }, _f.Manager.CommitPendingReleases());
    }

    // 追加効果の後の評価でも条件を満たさなければ、解除を予約しない
    [Test]
    public void 追加効果の後の評価でも条件を満たさなければ予約しない()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, () => { }, 10);

        CollectionAssert.IsEmpty(_f.Manager.CommitPendingReleases());
    }

    // 検証で見つかった場面: 粘性オイルの付いた味方のミラージュスワップ(近接)で、オイルが敵へ移った後の評価により
    // 「粘性オイルの付いていない味方の近接攻撃」の段(属性・攻撃タイプの条件と、攻撃者のデバフが無い条件のAND)が解除される
    [Test]
    public void 粘性オイルの付いた味方の入れ替えでオイルが移ると近接攻撃の段が解除される()
    {
        var oil = _f.CreateEffect<DebuffDataAsset>("粘性オイル");
        BuildOilStage(oil);
        ActivateStopper();
        _f.Effects.TryApply(_f.Player.Id, oil);

        _f.PlayerAttacksEnemyWithAdditionalEffect(AttributeType.None, AttackType.Melee, Swap, 10);

        CollectionAssert.AreEqual(new[] { "500解除" }, _f.Manager.CommitPendingReleases());
    }

    // 上と同じ段で、追加効果の無い近接攻撃なら、粘性オイルが付いたままなので解除されない(これまでどおり)
    [Test]
    public void 粘性オイルの付いた味方の追加効果の無い近接攻撃では解除されない()
    {
        var oil = _f.CreateEffect<DebuffDataAsset>("粘性オイル");
        BuildOilStage(oil);
        ActivateStopper();
        _f.Effects.TryApply(_f.Player.Id, oil);

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);

        CollectionAssert.IsEmpty(_f.Manager.CommitPendingReleases());
    }

    // ---- helpers ----

    // 「粘性オイルの付いていない味方の近接攻撃で解除」の段(止まるHP500)を持つ敵で組み立て直す。oilは組み立て直す前のfixtureで作ったものを使う
    void BuildOilStage(DebuffDataAsset oil)
    {
        var melee = ScriptableObject.CreateInstance<AttackAttributeReleaseCondition>();
        ReleaseConditionTestHelper.SetPrivateField(melee, "_requireAttackType", true);
        ReleaseConditionTestHelper.SetPrivateField(melee, "_attackType", AttackType.Melee);
        _created.Add(melee);
        var noOil = ScriptableObject.CreateInstance<AttackerDebuffAbsentReleaseCondition>();
        ReleaseConditionTestHelper.SetPrivateField(noOil, "_debuff", oil);
        _created.Add(noOil);

        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, melee, noOil));
    }
}
