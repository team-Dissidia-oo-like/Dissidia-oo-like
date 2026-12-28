using NUnit.Framework;
using UnityEngine;
using static ReleaseConditionTestHelper;

// 戦闘中に解除条件を表示するための、HpStopper単体の判定を検証する。
// - IsActive: 敵のHPバー下に解除条件を出してよい間(発動済みで解除が確定していない間。予約中も含む)
// - GetHitCountProgress(): 属性ヒット数の解除条件を持つ段の「現在の回数/必要な回数」。それ以外の段はnull
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパー.md「ゲームとしての仕様」(段ごとの解除条件)、
//       チケット #441「実装方針」(表示は発動済みで解除未確定の間。進捗は属性ヒット数の段だけ。必要数を超えて表示しない)
// 設計書から読み取れない前提: 進捗の取得API名 GetHitCountProgress() と戻り値 (int Current, int Required)? は実装側で決める。
//   - 属性ヒットの累計そのものは HpStopper.AddAttributeHits で足される(発動後のヒットだけを足す制御はHpStopperManagerの責務。HpStopperManager_ReleaseProgress_Testで検証)
//   - 1段に属性ヒット条件と別の条件が混在する場合の表示は設計書に無いため、ここでは扱わない
public class HpStopper_ReleaseProgress_Test
{
    readonly System.Collections.Generic.List<Object> _created = new();

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // 属性ヒット数の解除条件(属性・回数は実アセットと同じ設定項目)を持つ段を作る
    HpStopper CreateHitCountStopper(AttributeType attribute, int count)
    {
        var condition = ScriptableObject.CreateInstance<AttributeHitCountReleaseCondition>();
        SetPrivateField(condition, "_attribute", attribute);
        SetPrivateField(condition, "_count", count);
        _created.Add(condition);
        return new HpStopper(500, new HpStopperReleaseCondition[] { condition }, "発動", "解除");
    }

    // 回数以外の解除条件(判定結果を外から決められるStub)を1つ持つ段を作る
    HpStopper CreateStubStopper(bool result)
    {
        var condition = ScriptableObject.CreateInstance<ProgressStubCondition>();
        condition.Result = result;
        _created.Add(condition);
        return new HpStopper(500, new HpStopperReleaseCondition[] { condition }, "発動", "解除");
    }

    // 発動前の段は止まっていないので、表示対象にならない
    [Test]
    public void IsActive_発動前はfalse()
    {
        var stopper = CreateStubStopper(false);

        Assert.IsFalse(stopper.IsActive);
    }

    // 発動した段は止まっているので、表示対象になる
    [Test]
    public void IsActive_発動後はtrue()
    {
        var stopper = CreateStubStopper(false);

        stopper.TryActivate();

        Assert.IsTrue(stopper.IsActive);
    }

    // 解除予約中はまだ止まっているので、表示対象のまま(予約と確定の間で表示が消えない)
    [Test]
    public void IsActive_解除予約中はtrueのまま()
    {
        var stopper = CreateStubStopper(true);
        stopper.TryActivate();
        stopper.MarkPendingReleaseIfSatisfied(null, Attack());

        Assert.IsTrue(stopper.HasPendingRelease, "前提: 予約されているはず");
        Assert.IsTrue(stopper.IsActive);
    }

    // 解除が確定した段は止まっていないので、表示対象から外れる
    [Test]
    public void IsActive_解除確定後はfalse()
    {
        var stopper = CreateStubStopper(true);
        stopper.TryActivate();
        stopper.MarkPendingReleaseIfSatisfied(null, Attack());
        stopper.CommitPendingRelease();

        Assert.IsFalse(stopper.IsActive);
    }

    // 属性ヒット数の解除条件を持つ段は、発動直後の進捗が0/必要回数になる
    [Test]
    public void GetHitCountProgress_属性ヒット条件の段は発動直後0と必要回数を返す()
    {
        var stopper = CreateHitCountStopper(AttributeType.Water, 3);
        stopper.TryActivate();

        var progress = stopper.GetHitCountProgress();

        Assert.IsNotNull(progress);
        Assert.AreEqual(0, progress.Value.Current);
        Assert.AreEqual(3, progress.Value.Required);
    }

    // 累計に加えたヒット数が、現在の回数として返る
    [Test]
    public void GetHitCountProgress_累計に足した回数が現在の回数になる()
    {
        var stopper = CreateHitCountStopper(AttributeType.Water, 3);
        stopper.TryActivate();

        stopper.AddAttributeHits(AttributeType.Water, 2);

        var progress = stopper.GetHitCountProgress();
        Assert.AreEqual(2, progress.Value.Current);
        Assert.AreEqual(3, progress.Value.Required);
    }

    // 条件の属性と違う属性のヒットは、現在の回数に入らない
    [Test]
    public void GetHitCountProgress_別属性のヒットは現在の回数に入らない()
    {
        var stopper = CreateHitCountStopper(AttributeType.Water, 3);
        stopper.TryActivate();

        stopper.AddAttributeHits(AttributeType.Fire, 5);

        Assert.AreEqual(0, stopper.GetHitCountProgress().Value.Current);
    }

    // 必要回数を超えて累計が増えても、表示される現在の回数は必要回数で止まる
    [Test]
    public void GetHitCountProgress_必要回数を超えても現在の回数は必要回数で止まる()
    {
        var stopper = CreateHitCountStopper(AttributeType.Water, 3);
        stopper.TryActivate();

        stopper.AddAttributeHits(AttributeType.Water, 5);

        var progress = stopper.GetHitCountProgress();
        Assert.AreEqual(3, progress.Value.Current);
        Assert.AreEqual(3, progress.Value.Required);
    }

    // 属性ヒット数以外の解除条件だけを持つ段は、進捗を持たない(null)
    [Test]
    public void GetHitCountProgress_回数以外の条件の段はnull()
    {
        var stopper = CreateStubStopper(false);
        stopper.TryActivate();

        Assert.IsNull(stopper.GetHitCountProgress());
    }

    // 解除条件が1つも無い段は、進捗を持たない(null)
    [Test]
    public void GetHitCountProgress_解除条件が無い段はnull()
    {
        var stopper = new HpStopper(500, new HpStopperReleaseCondition[0], "発動", "解除");
        stopper.TryActivate();

        Assert.IsNull(stopper.GetHitCountProgress());
    }

    static HpStopperAttackInfo Attack() => new HpStopperAttackInfo(AttributeType.None, AttackType.Melee, 0, 1, 1, null, null);

    // 判定結果を外から決められる、回数以外の解除条件
    public class ProgressStubCondition : HpStopperReleaseCondition
    {
        public bool Result;

        public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack) => Result;
    }
}
