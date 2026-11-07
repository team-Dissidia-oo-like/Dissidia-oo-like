using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

// 追撃(もう一度発動): BattleLoop が、予約が追撃を持つとき、1回目の技のモーションと合計ダメージポップアップが終わった後に、
// 同じアビリティ・同じ選んだ相手で Execute を追撃としてもう一度呼び、1回目の予約(誘発トラップ → 反撃)は2回目の後に再生することの検証(ticket-387)。
// 根拠: Spec-Documents システム/アビリティ実行.md「バフによる追撃（もう一度発動）」・登場クラス表(BattleLoop)・「気をつける点」の HasHitWeakness の項、
//       設計判断/アビリティ実行.md D-256(1回目のモーションと合計ダメージポップアップの終わりを待ってから、同じアビリティ・同じ選んだ相手で Execute をもう一度呼ぶ。
//       1回目で選んだ相手が倒れていたら撃たない)・D-257(追撃するかは技を選んだ時点で決まる。追撃からは追撃しない)・
//       D-258(「1回目 → 2回目 → 1回目の予約(誘発トラップ → 反撃)」の順。反撃は1回だけ。三日月の兜はどちらかで弱点を突けば得る。HPストッパーの通知は行動の最後に1回)
// 共通の前提は ExtraTurnBattle の冒頭コメントを参照(全員HP1000・攻撃力25・守備力0。技は威力15)。
// ダメージの値はダメージ式(D-254・D-255など)に左右されるため、リテラルでは比べず、同じ戦闘で実際に減ったHPどうしを比べる。
// 行動する側の技は FollowUpAbilityDataAsset(名前は ExtraTurnBattle.AttackName にそろえる)で、追撃に必要なバフ(天性の銃使い相当)を本人に付けて使う。
// EditModeではUniTask.Yield(手番の終わりの次の周回)が進まないため、次の手番以降は検証しない。
// 設計書から決めきれず、こう仮定した点:
// - FollowUpAbilityDataAsset.RequiredBuff は BuffDataAsset 型の public フィールド
// - BattleLoop のコンストラクタは変更なし(既存の引数のまま)
// - 「使った本人が倒れていたら」は、1回目の実行の後にテストが本人のHPを0にすることで作る(実際に本人が1回目の間に倒れる経路は設計書に無いため)
public class BattleLoop_FollowUp_Test
{
    const string TrapName = "（トラップ）サンダークレイモア";

    ExtraTurnBattle _battle;
    BuffDataAsset _gunner;

    [TearDown]
    public void TearDown()
    {
        _battle?.Dispose();
        if (_gunner != null)
        {
            Object.DestroyImmediate(_gunner);
        }
    }

    // ---- 2回目が発動する ----

    // 追撃を持つ技は、1回目のモーションが終わると、同じキャラの同じ技がもう一度要求される
    [Test]
    public async Task RunAsync_追撃を持つと1回目のモーションの後に同じ技がもう一度要求される()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.AreEqual(2, _battle.Requests.Count);
        Assert.AreEqual(_battle.Actor.Id, _battle.Requests[1].ActorId);
        Assert.AreEqual(ExtraTurnBattle.AttackName, _battle.Requests[1].AbilityName);

        await _battle.StopAsync();
    }

    // 2回目は1回目で選んだ相手を狙う(敵が2体いても、選んだ敵0を狙う)
    [Test]
    public async Task RunAsync_2回目は1回目で選んだ相手を狙う()
    {
        Create(enemyCount: 2);
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.AreSame(_battle.Enemies[0], _battle.Requests[1].FocusTarget);

        await _battle.StopAsync();
    }

    // 2回目も1回目と同じ攻撃回数(3ヒット)
    [Test]
    public async Task RunAsync_2回目も1回目と同じ攻撃回数になる()
    {
        Create(attackCount: 3);
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(hits: 3);

        Assert.AreEqual(3, _battle.Requests[1].Hits.Count);

        await _battle.StopAsync();
    }

    // 2回目のヒットもHPに反映される: 2回目の後の選んだ敵のHPの減少量は、1回目の後の減少量(1回目の1発)の2倍
    [Test]
    public async Task RunAsync_2回目のヒットもダメージが入る()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        var hpBefore = _battle.Enemies[0].CurrentHp.CurrentValue;

        _battle.PlayMotion(); // 1回目
        var firstDamage = hpBefore - _battle.Enemies[0].CurrentHp.CurrentValue;
        Assert.That(firstDamage, Is.GreaterThan(0), "前提: 1回目でダメージが入っているはず");
        _battle.PlayMotion(); // 2回目

        Assert.AreEqual(firstDamage * 2, hpBefore - _battle.Enemies[0].CurrentHp.CurrentValue);

        await _battle.StopAsync();
    }

    // 敵の手番でも同じ処理を通す: 追撃のバフを持つ敵の技は、モーションの後にもう一度、同じ相手へ要求される
    [Test]
    public async Task RunAsync_敵の手番でも追撃する()
    {
        Create(playerActs: false, playerCount: 1);
        GiveGunner(_battle.Actor);
        _battle.Start();
        Assert.AreEqual(1, _battle.ActorAttackCount, "前提: 敵の1回目の技が要求されている");

        _battle.PlayMotion();

        Assert.AreEqual(2, _battle.ActorAttackCount);
        Assert.AreSame(_battle.Requests[0].FocusTarget, _battle.Requests[1].FocusTarget);

        await _battle.StopAsync();
    }

    // ---- 2回目を出すタイミング ----

    // 1回目のモーションの最中(ヒットを反映した後も、終了するまで)は、2回目を要求しない
    [Test]
    public async Task RunAsync_1回目のモーションが終わるまで2回目は要求されない()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.State.NotifyHit();

        Assert.AreEqual(1, _battle.Requests.Count);

        await _battle.StopAsync();
    }

    // 1回目の合計ダメージポップアップが表示中なら、消えるまで2回目を要求しない。消えたら要求する
    [Test]
    public async Task RunAsync_合計ダメージポップアップが消えるまで2回目は要求されない()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.State.NotifyHit();
        _battle.TotalDamage.NotifySpawned(); // 1回目の合計ダメージポップアップが出ている
        _battle.State.NotifyMotionFinished();
        Assert.AreEqual(1, _battle.Requests.Count, "合計ダメージポップアップの表示中は2回目を要求しないはず");

        _battle.TotalDamage.NotifyDisappeared();

        Assert.AreEqual(2, _battle.Requests.Count);

        await _battle.StopAsync();
    }

    // ---- 2回目が発動しない ----

    // 追撃のバフが無ければ、技は1回で終わり、手番の終わりへ進む
    [Test]
    public async Task RunAsync_追撃のバフが無ければ技は1回で手番が終わる()
    {
        Create();
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.AreEqual(1, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // 追撃からは追撃しない: 2回目のモーションが終わっても3回目は要求されず、手番の終わりへ進む
    [Test]
    public async Task RunAsync_2回目の後は追撃せず手番が終わる()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 1回目
        _battle.PlayMotion(); // 2回目

        Assert.AreEqual(2, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // 追撃するかは技を選んだ時点で決まる: 1回目の後、2回目の前に追撃のバフが外れていても2回目は発動する
    [Test]
    public async Task RunAsync_2回目の前にバフが外れていても2回目は発動する()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.Manager.TryRemoveEffect(_battle.Actor.Id, _gunner);
        Assert.IsFalse(_battle.Manager.GetActiveEffects(_battle.Actor.Id).Any(e => e.Asset == _gunner), "前提: 追撃のバフが外れているはず");

        _battle.PlayMotion();

        Assert.AreEqual(2, _battle.ActorAttackCount);

        await _battle.StopAsync();
    }

    // 1回目で選んだ相手が倒れていたら、2回目は発動しない(生きている別の敵も狙い直さない)。手番の終わりへ進む
    [Test]
    public async Task RunAsync_1回目で選んだ相手が倒れたら2回目は発動しない()
    {
        Create(enemyCount: 2);
        GiveGunner(_battle.Actor);
        _battle.Enemies[0].SetCurrentHp(1); // 1回目の1発で倒れる(倒れたことは下の前提で確かめる)
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.Enemies[0].IsAlive, "前提: 選んだ敵は1回目で倒れているはず");
        Assert.IsTrue(_battle.Enemies[1].IsAlive, "前提: 別の敵は生きているはず");
        Assert.AreEqual(1, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // 使った本人が倒れていたら、2回目は発動しない
    [Test]
    public async Task RunAsync_使った本人が倒れていたら2回目は発動しない()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.Actor.SetCurrentHp(0);
        Assert.IsFalse(_battle.Actor.IsAlive, "前提: 本人が倒れているはず");

        _battle.PlayMotion();

        Assert.AreEqual(1, _battle.ActorAttackCount);

        await _battle.StopAsync();
    }

    // ---- 1回目の予約(誘発トラップ・反撃)の再生 ----

    // 反撃は2回目の後に1回だけ: 反撃の構えを持つ敵を撃つと、要求は「技 → 技 → 反撃」の順で、反撃は1件
    [Test]
    public async Task RunAsync_反撃は2回目の後に1回だけ再生される()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.GiveCounterStance(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 1回目
        Assert.AreEqual(ExtraTurnBattle.AttackName, _battle.Requests[1].AbilityName, "1回目の直後は反撃ではなく2回目が来るはず");
        _battle.PlayMotion(); // 2回目
        _battle.PlayMotion(); // 反撃

        CollectionAssert.AreEqual(
            new[] { ExtraTurnBattle.AttackName, ExtraTurnBattle.AttackName, "反撃" },
            _battle.Requests.Select(r => r.AbilityName).ToArray());

        await _battle.StopAsync();
    }

    // 誘発トラップは2回目の後に1回だけ: 絶対の大魔導士を持つ本人がトラップ付きの敵を撃つと、要求は「技 → 技 → 誘発トラップ」の順
    [Test]
    public async Task RunAsync_誘発トラップは2回目の後に再生される()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.GiveTrapTrigger(_battle.Actor);
        _battle.GiveTrap(_battle.Enemies[0], _battle.Actor, TrapName);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 1回目
        Assert.AreEqual(ExtraTurnBattle.AttackName, _battle.Requests[1].AbilityName, "1回目の直後は誘発トラップではなく2回目が来るはず");
        _battle.PlayMotion(); // 2回目
        _battle.PlayMotion(); // 誘発トラップ

        CollectionAssert.AreEqual(
            new[] { ExtraTurnBattle.AttackName, ExtraTurnBattle.AttackName, TrapName },
            _battle.Requests.Select(r => r.AbilityName).ToArray());

        await _battle.StopAsync();
    }

    // 1回目の予約は「誘発トラップ → 反撃」の順に、2回目の後で再生される
    [Test]
    public async Task RunAsync_2回目の後に誘発トラップ_反撃の順で再生される()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.GiveTrapTrigger(_battle.Actor);
        _battle.GiveTrap(_battle.Enemies[0], _battle.Actor, TrapName);
        _battle.GiveCounterStance(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 1回目
        _battle.PlayMotion(); // 2回目
        _battle.PlayMotion(); // 誘発トラップ
        _battle.PlayMotion(); // 反撃

        CollectionAssert.AreEqual(
            new[] { ExtraTurnBattle.AttackName, ExtraTurnBattle.AttackName, TrapName, "反撃" },
            _battle.Requests.Select(r => r.AbilityName).ToArray());

        await _battle.StopAsync();
    }

    // ---- 三日月の兜の追加ターン ----

    // 1回目だけ弱点を突いた(2回目は突かなかった)ときも、追加ターンを得る
    [Test]
    public async Task RunAsync_1回目だけ弱点を突いても追加ターンを得る()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack(); // 1回目の実行は弱点
        NotWeak(_battle.Enemies[0]); // 2回目の実行は弱点ではない

        _battle.PlayMotion(); // 1回目
        Assert.IsFalse(_battle.Requests[1].Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsWeakness), "前提: 2回目は弱点を突いていないはず");
        _battle.PlayMotion(); // 2回目

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 2回目だけ弱点を突いた(1回目は突かなかった)ときも、追加ターンを得る
    [Test]
    public async Task RunAsync_2回目だけ弱点を突いても追加ターンを得る()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.GiveHelm(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack(); // 1回目の実行は弱点ではない
        Weak(_battle.Enemies[0]); // 2回目の実行は弱点

        _battle.PlayMotion(); // 1回目
        Assert.IsTrue(_battle.Requests[1].Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsWeakness), "前提: 2回目は弱点を突いているはず");
        _battle.PlayMotion(); // 2回目

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 1回目・2回目のどちらでも弱点を突かなければ、追加ターンを得ず手番が終わる
    [Test]
    public async Task RunAsync_どちらでも弱点を突かなければ追加ターンを得ない()
    {
        Create();
        GiveGunner(_battle.Actor);
        _battle.GiveHelm(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 1回目
        _battle.PlayMotion(); // 2回目

        Assert.IsFalse(_battle.IsSelecting);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // ---- HPストッパーの通知 ----

    // HPストッパーの通知は行動の最後に1回: 1回目でストッパーが発動しても、通知は2回目の前には出ず、2回目の後に出る
    [Test]
    public async Task RunAsync_HPストッパーの通知は2回目の後に出る()
    {
        Create(enemy0StopHp: 990);
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 1回目でHPが990で止まり、ストッパーが発動する
        Assert.IsTrue(_battle.Enemies[0].HpStopper.HasActivated, "前提: ストッパーが発動しているはず");
        Assert.AreEqual(2, _battle.ActorAttackCount, "通知を待たずに2回目が要求されるはず");
        Assert.IsFalse(_battle.StopperNotice.IsPlaying.CurrentValue, "2回目の前に通知は出ないはず");
        _battle.PlayMotion(); // 2回目

        Assert.IsTrue(_battle.StopperNotice.IsPlaying.CurrentValue);

        await _battle.StopAsync();
    }

    // ---- 部品 ----

    // 行動する側(味方0、playerActs=falseなら敵0)が追撃の技を1つ持つ対戦を作る。追撃に必要なバフは _gunner(まだ誰にも付けない)
    void Create(bool playerActs = true, int playerCount = 2, int enemyCount = 1, int attackCount = 1, int enemy0StopHp = 0)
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
            PlayerActs = playerActs,
            PlayerCount = playerCount,
            EnemyCount = enemyCount,
            AttackCount = attackCount,
            Enemy0StopHp = enemy0StopHp,
            Ability = followUp,
        });
    }

    void GiveGunner(CharacterStatus owner)
    {
        _battle.AssertParticipants(owner);
        Assert.IsTrue(_battle.Manager.TryApply(owner.Id, _gunner, owner), "前提: 追撃のバフが付かなかった");
    }

    static void Weak(CharacterStatus target) => WeaknessTestHelper.SetResistance(target, AttributeType.Fire, -0.5f);

    static void NotWeak(CharacterStatus target) => WeaknessTestHelper.SetResistance(target, AttributeType.Fire, 0f);
}
