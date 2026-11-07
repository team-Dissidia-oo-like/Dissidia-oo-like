using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using R3;
using UnityEngine;

// 追撃の合計ダメージ: BattleLoop を通したとき、追撃する1回目の終わりには合計ダメージが流れず、2回目の終わりに両方の合算が1回流れること、
// 2回目を撃たなかったときは1回目の合計が流れることの検証(ticket-387)。
// 根拠: 2026-11-07 ユーザー判断(設計書には未反映。コーディネーター経由で受けた仕様)
//   - 追撃するとき、1回目では終了時の合計ダメージを表示しない。2回目の終わりに、1回目と2回目を足した合計を対象ごとに表示する
//   - 1回目で相手を倒して2回目を撃たないときは、1回目の合計を表示する(BattleLoop が ReleaseHeldTotalDamage を呼ぶ)
//   - 単発(合わせたヒット数が1)は表示しない。追撃しない技・トラップ・反撃の合計の出方は変わらない
//   表示すべき合計は AbilityMotionState.OnTotalDamage で観測する。
// 共通の前提は ExtraTurnBattle の冒頭コメント、追撃の前提は BattleLoop_FollowUp_Test の冒頭コメントを参照。
// ダメージの値はダメージ式に左右されるため、リテラルでは比べず、同じ戦闘で実際に出た値(1回目の OnMotionFinished の内訳・2回目の要求のヒット)と比べる。
// 設計書・仕様から決めきれず、こう仮定した点:
// - 「使った本人が倒れて2回目を撃たない」ときも「2回目を撃たなかったとき」に含め、1回目の合計が流れる
public class BattleLoop_FollowUpTotalDamage_Test
{
    ExtraTurnBattle _battle;
    BuffDataAsset _gunner;
    readonly List<IReadOnlyList<AbilityHitTargetDamage>> _totals = new();
    readonly List<IReadOnlyList<AbilityHitTargetDamage>> _finished = new();
    readonly List<System.IDisposable> _subscriptions = new();

    [TearDown]
    public void TearDown()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
        _subscriptions.Clear();
        _totals.Clear();
        _finished.Clear();
        _battle?.Dispose();
        if (_gunner != null)
        {
            Object.DestroyImmediate(_gunner);
        }
    }

    // ---- 2回目を撃つとき ----

    // 追撃する1回目のモーションが終わっても、合計ダメージは流れない
    [Test]
    public async Task RunAsync_追撃する1回目の後には合計が流れない()
    {
        Create(attackCount: 2);
        GiveGunner();
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(hits: 2); // 1回目

        Assert.AreEqual(2, _battle.ActorAttackCount, "前提: 2回目が要求されているはず");
        Assert.IsEmpty(_totals);

        await _battle.StopAsync();
    }

    // 2回目のモーションが終わると、合計ダメージが1回だけ流れる
    [Test]
    public async Task RunAsync_2回目の後に合計が1回だけ流れる()
    {
        Create(attackCount: 2);
        GiveGunner();
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(hits: 2); // 1回目
        _battle.PlayMotion(hits: 2); // 2回目

        Assert.AreEqual(1, _totals.Count);

        await _battle.StopAsync();
    }

    // 2回目の後の合計は、1回目の合計(1回目の OnMotionFinished の内訳)と2回目のヒットのダメージの和を足したもの
    [Test]
    public async Task RunAsync_2回目の後の合計は1回目と2回目の合算()
    {
        Create(attackCount: 2);
        GiveGunner();
        var target = _battle.Enemies[0];
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(hits: 2); // 1回目
        var first = TotalOf(_finished[0], target);
        var second = _battle.Requests[1].Hits.SelectMany(h => h.TargetDamages).Where(d => d.Target == target).Sum(d => d.Damage);
        Assert.That(first, Is.GreaterThan(0), "前提: 1回目でダメージが入っているはず");
        Assert.That(second, Is.GreaterThan(0), "前提: 2回目のヒットにダメージがあるはず");
        _battle.PlayMotion(hits: 2); // 2回目

        Assert.AreEqual(first + second, TotalOf(_totals.Single(), target));

        await _battle.StopAsync();
    }

    // 1回ずつは単発(1ヒット)でも、合わせて2ヒットになるので、2回目の後に合計が流れる
    [Test]
    public async Task RunAsync_単発の技でも追撃すれば2回目の後に合計が流れる()
    {
        Create(attackCount: 1);
        GiveGunner();
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 1回目
        Assert.IsEmpty(_totals, "1回目の後には流れないはず");
        _battle.PlayMotion(); // 2回目

        Assert.AreEqual(1, _totals.Count);

        await _battle.StopAsync();
    }

    // 2回目の後に反撃(単発)が続いても、合計ダメージが増えて流れることはない(2回目の後の1回だけ)
    [Test]
    public async Task RunAsync_2回目の後の反撃では合計は流れない()
    {
        Create(attackCount: 2);
        GiveGunner();
        _battle.GiveCounterStance(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(hits: 2); // 1回目
        _battle.PlayMotion(hits: 2); // 2回目
        Assert.AreEqual("反撃", _battle.Requests[2].AbilityName, "前提: 2回目の後に反撃が要求されているはず");
        _battle.PlayMotion(); // 反撃

        Assert.AreEqual(1, _totals.Count);

        await _battle.StopAsync();
    }

    // ---- 2回目を撃たないとき ----

    // 1回目で選んだ相手を倒して2回目を撃たないときは、1回目の合計が1回流れる(値は1回目の OnMotionFinished の内訳と同じ)
    [Test]
    public async Task RunAsync_1回目で相手を倒して2回目を撃たないときは1回目の合計が流れる()
    {
        Create(attackCount: 2, enemyCount: 2);
        GiveGunner();
        var target = _battle.Enemies[0];
        target.SetCurrentHp(1); // 1回目の1発で倒れる
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(hits: 2); // 1回目

        Assert.IsFalse(target.IsAlive, "前提: 選んだ相手は1回目で倒れているはず");
        Assert.AreEqual(1, _battle.ActorAttackCount, "前提: 2回目は撃たないはず");
        Assert.AreEqual(1, _totals.Count);
        Assert.AreEqual(TotalOf(_finished[0], target), TotalOf(_totals[0], target));

        await _battle.StopAsync();
    }

    // 使った本人が倒れて2回目を撃たないときも、1回目の合計が1回流れる
    [Test]
    public async Task RunAsync_本人が倒れて2回目を撃たないときは1回目の合計が流れる()
    {
        Create(attackCount: 2);
        GiveGunner();
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.Actor.SetCurrentHp(0);
        Assert.IsFalse(_battle.Actor.IsAlive, "前提: 本人が倒れているはず");

        _battle.PlayMotion(hits: 2); // 1回目

        Assert.AreEqual(1, _battle.ActorAttackCount, "前提: 2回目は撃たないはず");
        Assert.AreEqual(1, _totals.Count);

        await _battle.StopAsync();
    }

    // ---- 追撃しないとき(これまでどおり) ----

    // 追撃のバフが無い複数ヒットの技は、これまでどおり1回目の終わりに合計が1回流れる
    [Test]
    public async Task RunAsync_追撃しない技は技の後に合計が1回流れる()
    {
        Create(attackCount: 2);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(hits: 2);

        Assert.AreEqual(1, _battle.ActorAttackCount, "前提: 追撃しないはず");
        Assert.AreEqual(1, _totals.Count);

        await _battle.StopAsync();
    }

    // 追撃のバフが無い単発の技は、これまでどおり合計が流れない
    [Test]
    public async Task RunAsync_追撃しない単発の技は合計が流れない()
    {
        Create(attackCount: 1);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsEmpty(_totals);

        await _battle.StopAsync();
    }

    // ---- 部品 ----

    // 行動する側(味方0)が追撃の技を1つ持つ対戦を作り、合計ダメージと終了の通知を記録し始める
    void Create(int attackCount, int enemyCount = 1)
    {
        _gunner = ScriptableObject.CreateInstance<BuffDataAsset>();
        _gunner.Name = "天性の銃使い（テスト用）";
        _gunner.DurationTurns = 5;
        _gunner.Frame = EffectFrame.Silver;
        _gunner.Category = BuffCategory.Other;
        AbilityUseTestFixture.EnsureStatusEffectId(_gunner); // バフの判定はIdで行われるため採番する

        var followUp = ScriptableObject.CreateInstance<FollowUpAbilityDataAsset>(); // 破棄は ExtraTurnBattle が行う
        followUp.RequiredBuff = _gunner;
        followUp.MotionStateName = "AquaBullet";
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options
        {
            EnemyCount = enemyCount,
            AttackCount = attackCount,
            Ability = followUp,
        });
        _subscriptions.Add(_battle.State.OnTotalDamage.Subscribe(_totals.Add));
        _subscriptions.Add(_battle.State.OnMotionFinished.Subscribe(_finished.Add));
    }

    void GiveGunner()
    {
        _battle.AssertParticipants(_battle.Actor);
        Assert.IsTrue(_battle.Manager.TryApply(_battle.Actor.Id, _gunner, _battle.Actor), "前提: 追撃のバフが付かなかった");
    }

    // 対象ごとの合計の一覧から、その対象の合計を取り出す(1件だけあるはず)
    static int TotalOf(IReadOnlyList<AbilityHitTargetDamage> totals, CharacterStatus target) =>
        totals.Single(t => t.Target == target).Damage;
}
