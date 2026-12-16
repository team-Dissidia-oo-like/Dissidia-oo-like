using NUnit.Framework;
using UnityEngine;
using static ActivationConditionTestHelper;

// 発動条件「使う敵自身のHPストッパーの、指定した段が止まっている」(HpStopperStageActiveConditionDataAsset)の判定を検証する。
// 「止まっている」= 止まった後、解除が確定する前(予約されただけの間はまだ止まっているとみなす)。段の番号はEnemyDataAssetの並び順で0始まり(D-286)。
// 根拠: Spec-Documents システム/Battle/敵AI/発動条件.md、設計判断/敵AI/README.md D-286、
//       ゲームデータ モリコー(Hard)の粘性オイル(1段目で止まっている間だけ使う。止まる前と1段目の解除後は使わない)
// 設計書に無い前提: 設定項目「段の番号」は public int StageIndex(既存の発動条件と同じくpublicフィールド)。
//                   HPストッパーの組み立ては HpStopperBattleFixture(冒頭コメントの前提を参照)。敵はHP2500、段は1500・750(モリコーHard相当)
public class HpStopperStageActiveConditionDataAsset_Test
{
    HpStopperStageActiveConditionDataAsset _condition;
    AbilityDataAsset _ability;
    HpStopperBattleFixture _f;
    RecordingReleaseCondition _firstRelease;
    RecordingReleaseCondition _secondRelease;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<HpStopperStageActiveConditionDataAsset>();
        _condition.StageIndex = 0;
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        _f = new HpStopperBattleFixture();
        _firstRelease = _f.CreateRecorder(false);
        _secondRelease = _f.CreateRecorder(false);
        _f.Build(2500, 50f, HpStopperBattleFixture.Stage(1500, _firstRelease), HpStopperBattleFixture.Stage(750, _secondRelease));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
        Object.DestroyImmediate(_ability);
        _f.Dispose();
    }

    bool IsSatisfied() => _condition.IsSatisfied(Context(_f.Enemy, _ability, _f.Player));

    void StopFirstStage() => _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 1000);

    void ReleaseFirstStage()
    {
        _firstRelease.Result = true;
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);
        _f.Manager.CommitPendingReleases();
    }

    // 1段目で止まる前(HPが止まるHPより上)は成立しない
    [Test]
    public void 止まる前は成立しない()
    {
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 999); // HP1501。止まるHPの1つ手前

        Assert.IsFalse(IsSatisfied());
    }

    // 1段目で止まったら成立する
    [Test]
    public void 指定の段で止まったら成立する()
    {
        StopFirstStage();

        Assert.IsTrue(IsSatisfied());
    }

    // 解除が予約されただけで確定していない間は、まだ止まっているとみなして成立する
    [Test]
    public void 解除が予約されただけの間はまだ成立する()
    {
        StopFirstStage();
        _firstRelease.Result = true;
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);
        Assert.IsTrue(_f.Enemy.HpStopper.HasPendingRelease, "前提: 解除が予約されていない");

        Assert.IsTrue(IsSatisfied());
    }

    // 1段目の解除が確定した後は成立しない(2段目にまだ止まっていなくても、止まっていても)
    [Test]
    public void 指定の段の解除が確定したら成立しない()
    {
        StopFirstStage();
        ReleaseFirstStage();

        Assert.IsFalse(IsSatisfied());
    }

    // 1段目の解除後に2段目で止まっても、1段目を指定した条件は成立しない
    [Test]
    public void 次の段で止まっても前の段を指定した条件は成立しない()
    {
        StopFirstStage();
        ReleaseFirstStage();

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 1000); // 2段目で止める

        Assert.IsFalse(IsSatisfied());
    }

    // 2段目を指定した条件は、1段目で止まっている間は成立しない
    [Test]
    public void 前の段で止まっている間は次の段を指定した条件は成立しない()
    {
        _condition.StageIndex = 1;
        StopFirstStage();

        Assert.IsFalse(IsSatisfied());
    }

    // 2段目を指定した条件は、1段目の解除後、2段目で止まる前は成立しない
    [Test]
    public void 次の段を指定した条件は次の段で止まる前は成立しない()
    {
        _condition.StageIndex = 1;
        StopFirstStage();
        ReleaseFirstStage();

        Assert.IsFalse(IsSatisfied());
    }

    // 2段目を指定した条件は、2段目で止まったら成立する
    [Test]
    public void 次の段を指定した条件は次の段で止まったら成立する()
    {
        _condition.StageIndex = 1;
        StopFirstStage();
        ReleaseFirstStage();

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 1000);

        Assert.IsTrue(IsSatisfied());
    }

    // すべての段の解除が確定して段が無くなったら成立しない
    [Test]
    public void すべての段が解除されたら成立しない()
    {
        _condition.StageIndex = 1;
        StopFirstStage();
        ReleaseFirstStage();
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 1000);
        _secondRelease.Result = true;
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);
        _f.Manager.CommitPendingReleases();
        Assert.IsNull(_f.Enemy.HpStopper, "前提: 段が残っている");

        Assert.IsFalse(IsSatisfied());
    }

    // 存在しない段の番号(2段しか無い敵に3段目=2)を指定しても、成立せず例外も投げない
    [Test]
    public void 存在しない段の番号なら成立しない()
    {
        _condition.StageIndex = 2;
        StopFirstStage();

        Assert.IsFalse(IsSatisfied());
    }

    // HPストッパーを持たないキャラが使っても、成立せず例外も投げない
    [Test]
    public void HPストッパーを持たないキャラなら成立しない()
    {
        var actor = Enemy();

        Assert.IsFalse(_condition.IsSatisfied(Context(actor, _ability, _f.Player)));
    }

    // 見るのは使う敵自身の段: 相手(プレイヤー)側の状態ではなく、行動者のストッパーで判定する
    [Test]
    public void 見るのは使う敵自身の段()
    {
        StopFirstStage();
        var otherActor = Enemy();

        Assert.IsFalse(_condition.IsSatisfied(Context(otherActor, _ability, _f.Player)), "止まっている敵とは別の行動者で成立した");
        Assert.IsTrue(_condition.IsSatisfied(Context(_f.Enemy, _ability, _f.Player)));
    }
}
