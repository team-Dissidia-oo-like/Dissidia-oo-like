using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.TestTools;

// AbilityMotionState が、終了時の合計ダメージを「表示すべきとき」だけ OnTotalDamage で流すことの検証(ticket-387)。
// 根拠: 2026-11-07 ユーザー判断(設計書には未反映。コーディネーター経由で受けた仕様)
//   - 追撃するとき、1回目では終了時の合計ダメージを表示しない。2回目の終わりに、1回目と2回目を足した合計を対象ごとに表示する
//   - 1回目で相手を倒して2回目を撃たないときは、1回目の合計を表示する(BattleLoop が ReleaseHeldTotalDamage を呼ぶ)
//   - これまでどおり、単発(合わせたヒット数が1)の技は合計を表示しない。追撃しない技・トラップ・反撃の合計の出方は変わらない
//   - 公開API: OnTotalDamage(NotifyMotionFinished の中で OnMotionFinished より先に流れる)・ReleaseHeldTotalDamage()・
//     AbilityMotionRequest の holdsTotalDamage(追撃する1回目)・continuesTotalDamage(追撃の2回目)。
//     OnMotionFinished の内訳は、その時点で足し込まれている対象ごとの合計(2回目では1回目との合算)
// ここで渡すダメージはテストが決めた入力(ダメージ式は通らない)なので、合計は入力の和と比べる。
// 設計書・仕様から決めきれず、テストにしなかった点は最終報告を参照(Release の後に続ける要求が来たとき、持ち越しの無いまま続ける要求が来たとき)。
public class AbilityMotionState_TotalDamage_Test
{
    static readonly Regex AnyMessage = new(".*");

    AbilityMotionState _state;
    CharacterStatus _a;
    CharacterStatus _b;
    List<IReadOnlyList<AbilityHitTargetDamage>> _totals;
    List<IReadOnlyList<AbilityHitTargetDamage>> _finished;
    List<string> _order;
    List<System.IDisposable> _subscriptions;

    [SetUp]
    public void SetUp()
    {
        _state = new AbilityMotionState();
        _a = CreateCharacter("a", "敵A");
        _b = CreateCharacter("b", "敵B");
        _totals = new List<IReadOnlyList<AbilityHitTargetDamage>>();
        _finished = new List<IReadOnlyList<AbilityHitTargetDamage>>();
        _order = new List<string>();
        _subscriptions = new List<System.IDisposable>
        {
            _state.OnTotalDamage.Subscribe(t => { _totals.Add(t); _order.Add("total"); }),
            _state.OnMotionFinished.Subscribe(f => { _finished.Add(f); _order.Add("finished"); }),
        };
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
    }

    // ---- 追撃しない要求(これまでどおり) ----

    // 追撃しない2ヒットの要求の終わりに、合計ダメージが1回、対象ごとの入力の和で流れる
    [Test]
    public void NotifyMotionFinished_追撃しない2ヒットの要求では合計が流れる()
    {
        Play(Request(Hit(_a, 10), Hit(_a, 15)));

        Assert.AreEqual(1, _totals.Count);
        Assert.AreEqual(10 + 15, TotalOf(_totals[0], _a));
    }

    // 追撃しない単発(1ヒット)の要求では、合計ダメージは流れない
    [Test]
    public void NotifyMotionFinished_単発の要求では合計が流れない()
    {
        Play(Request(Hit(_a, 10)));

        Assert.IsEmpty(_totals);
    }

    // 合計ダメージは終了の通知(OnMotionFinished)より先に流れる
    [Test]
    public void NotifyMotionFinished_合計はOnMotionFinishedより先に流れる()
    {
        Play(Request(Hit(_a, 10), Hit(_a, 15)));

        CollectionAssert.AreEqual(new[] { "total", "finished" }, _order);
    }

    // ---- 追撃する1回目(持ち越す要求) ----

    // 合計を持ち越す要求(追撃する1回目)の終わりには、合計ダメージは流れない
    [Test]
    public void NotifyMotionFinished_持ち越す要求では合計が流れない()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));

        Assert.IsEmpty(_totals);
    }

    // 合計を持ち越す要求でも、終了の通知(OnMotionFinished)は流れ、内訳は1回目の対象ごとの合計
    [Test]
    public void NotifyMotionFinished_持ち越す要求でもOnMotionFinishedは1回目の合計で流れる()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));

        Assert.AreEqual(1, _finished.Count);
        Assert.AreEqual(10 + 15, TotalOf(_finished[0], _a));
    }

    // ---- 追撃の2回目(続ける要求) ----

    // 追撃の2回目の終わりに、1回目と2回目を足した合計ダメージが1回だけ流れる(1回目の終わりと合わせて1回)
    [Test]
    public void NotifyMotionFinished_続ける要求の終わりに合算が1回だけ流れる()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));
        Play(Request(continues: true, hits: new[] { Hit(_a, 20), Hit(_a, 5) }));

        Assert.AreEqual(1, _totals.Count);
        Assert.AreEqual(10 + 15 + 20 + 5, TotalOf(_totals[0], _a));
    }

    // 追撃の2回目の OnMotionFinished の内訳は、1回目との合算
    [Test]
    public void NotifyMotionFinished_続ける要求のOnMotionFinishedの内訳は合算()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));
        Play(Request(continues: true, hits: new[] { Hit(_a, 20), Hit(_a, 5) }));

        Assert.AreEqual(10 + 15 + 20 + 5, TotalOf(_finished[1], _a));
    }

    // 合算は対象ごと: 1回目はAだけ、2回目はAとBに当たったとき、Aは両方の和、Bは2回目の和
    [Test]
    public void NotifyMotionFinished_合算は対象ごとに足される()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));
        Play(Request(continues: true, hits: new[] { Hit2(_a, 20, _b, 7), Hit2(_a, 5, _b, 3) }));

        Assert.AreEqual(10 + 15 + 20 + 5, TotalOf(_totals[0], _a));
        Assert.AreEqual(7 + 3, TotalOf(_totals[0], _b));
    }

    // 1回ずつは単発でも、合わせたヒット数が2なら、2回目の終わりに合算が流れる
    [Test]
    public void NotifyMotionFinished_単発どうしでも合わせて2ヒットなら合算が流れる()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10) }));
        Play(Request(continues: true, hits: new[] { Hit(_a, 20) }));

        Assert.AreEqual(1, _totals.Count);
        Assert.AreEqual(10 + 20, TotalOf(_totals[0], _a));
    }

    // 持ち越したまま、続けない(通常の)要求が来たら、合計は始め直す: その要求の終わりの合計は、その要求のぶんだけ
    [Test]
    public void RequestMotion_持ち越し中に続けない要求が来たら合計を始め直す()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));
        Play(Request(Hit(_a, 20), Hit(_a, 5)));

        Assert.AreEqual(1, _totals.Count);
        Assert.AreEqual(20 + 5, TotalOf(_totals[0], _a));
    }

    // 持ち越したまま、続けない要求が来たら、持ち越した合計を捨てることを警告する
    [Test]
    public void RequestMotion_持ち越し中に続けない要求が来たら警告が出る()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        _state.RequestMotion(Request(Hit(_a, 20), Hit(_a, 5)));
    }

    // ---- 2回目を撃たなかったとき(ReleaseHeldTotalDamage) ----

    // 持ち越した後に ReleaseHeldTotalDamage を呼ぶと、1回目の合計が1回流れる
    [Test]
    public void ReleaseHeldTotalDamage_持ち越した1回目の合計が流れる()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));

        _state.ReleaseHeldTotalDamage();

        Assert.AreEqual(1, _totals.Count);
        Assert.AreEqual(10 + 15, TotalOf(_totals[0], _a));
    }

    // ReleaseHeldTotalDamage を2回呼んでも、流れるのは1回だけ
    [Test]
    public void ReleaseHeldTotalDamage_2回呼んでも1回だけ流れる()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));

        _state.ReleaseHeldTotalDamage();
        _state.ReleaseHeldTotalDamage();

        Assert.AreEqual(1, _totals.Count);
    }

    // 持ち越した1回目が単発(1ヒット)なら、ReleaseHeldTotalDamage でも合計は流れない(単発は合計を出さない)
    [Test]
    public void ReleaseHeldTotalDamage_持ち越した1回目が単発なら流れない()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10) }));

        _state.ReleaseHeldTotalDamage();

        Assert.IsEmpty(_totals);
    }

    // 持ち越していない(追撃しない要求の後)ときは、ReleaseHeldTotalDamage を呼んでも何も流れない(要求の終わりの1回だけ)
    [Test]
    public void ReleaseHeldTotalDamage_持ち越していなければ何も流れない()
    {
        Play(Request(Hit(_a, 10), Hit(_a, 15)));

        _state.ReleaseHeldTotalDamage();

        Assert.AreEqual(1, _totals.Count);
    }

    // 一度も要求していないときに ReleaseHeldTotalDamage を呼んでも、何も流れない
    [Test]
    public void ReleaseHeldTotalDamage_要求の前に呼んでも何も流れない()
    {
        _state.ReleaseHeldTotalDamage();

        Assert.IsEmpty(_totals);
    }

    // 追撃の2回目で合算を流した後に ReleaseHeldTotalDamage を呼んでも、もう流れない(持ち越しは残っていない)
    [Test]
    public void ReleaseHeldTotalDamage_2回目で合算を流した後は何も流れない()
    {
        Play(Request(holds: true, hits: new[] { Hit(_a, 10), Hit(_a, 15) }));
        Play(Request(continues: true, hits: new[] { Hit(_a, 20), Hit(_a, 5) }));

        _state.ReleaseHeldTotalDamage();

        Assert.AreEqual(1, _totals.Count);
    }

    // ---- 部品 ----

    // 要求を出し、全ヒットを反映して終了する
    void Play(AbilityMotionRequest request)
    {
        _state.RequestMotion(request);
        for (var i = 0; i < request.Hits.Count; i++)
        {
            _state.NotifyHit();
        }
        _state.NotifyMotionFinished();
    }

    static AbilityMotionRequest Request(params AbilityHit[] hits) => Request(false, false, hits);

    static AbilityMotionRequest Request(bool holds = false, bool continues = false, AbilityHit[] hits = null) =>
        new AbilityMotionRequest("actor", "2-アクアバレット", "AquaBullet", hits, AttributeType.None, AttackType.Ranged,
            holdsTotalDamage: holds, continuesTotalDamage: continues);

    static AbilityHit Hit(CharacterStatus target, int damage) =>
        new AbilityHit(new[] { new AbilityHitTargetDamage(target, damage) });

    static AbilityHit Hit2(CharacterStatus target1, int damage1, CharacterStatus target2, int damage2) =>
        new AbilityHit(new[] { new AbilityHitTargetDamage(target1, damage1), new AbilityHitTargetDamage(target2, damage2) });

    // 対象ごとの合計の一覧から、その対象の合計を取り出す(1件だけあるはず)
    static int TotalOf(IReadOnlyList<AbilityHitTargetDamage> totals, CharacterStatus target) =>
        totals.Single(t => t.Target == target).Damage;

    // 合計しても倒れないHPの、生きている敵
    static CharacterStatus CreateCharacter(string id, string name)
    {
        var character = new CharacterStatus(id, name, null, CharacterTeam.Enemy, speed: 10f, attack: 10f, defense: 0f, maxHp: 1000);
        character.SetCurrentHp(1000);
        Assert.IsTrue(character.IsAlive, "前提: 対象が生きていない");
        return character;
    }
}
