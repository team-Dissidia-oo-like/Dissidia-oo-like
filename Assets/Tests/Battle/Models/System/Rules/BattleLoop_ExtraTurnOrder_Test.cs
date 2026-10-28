using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

// 追加ターンと、同じ技の後に起きる出来事(誘発トラップ・反撃・HPストッパーの通知・合計ダメージポップアップ)の順序の検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/アビリティ実行.md「反撃（カウンター）」の「順序」(誘発トラップ → 反撃 → HPストッパーの通知 → 追加ターン → 手番の終わり。
//       反撃で攻撃者が倒れたら追加ターンを得ない。追加ターンで使った技も通常の技と同じ扱いで、攻撃を受けた者は反撃する)、システム/ターン進行.md(「気をつける点」: HPストッパーの通知と
//       合計ダメージポップアップが消えるのを待ってから追加ターンを始める。追加ターンの技でもHPストッパーの通知などは通常の手番と同じに起きる)、
//       設計判断/アビリティ実行.md D-229(弱点を突いたか=追加ターンの判定は誘発トラップの前に読む)・D-232(倒れた反撃の持ち主・攻撃者は見送る)
// 共通の前提・仮定は ExtraTurnBattle の冒頭コメントを参照。追加ターンの開始は「アビリティ選択が再開される」ことで観測する。
// 書かないこと: 誘発トラップで「攻撃者本人」が倒れる場合(トラップは持ち主かその陣営にしか当たらず、攻撃者を巻き込む経路が現状無いため作れない)
public class BattleLoop_ExtraTurnOrder_Test
{
    const string TrapName = "（トラップ）サンダークレイモア";

    ExtraTurnBattle _battle;

    [TearDown]
    public void TearDown() => _battle?.Dispose();

    // ---- 反撃 ----

    // 技のモーションの後、反撃が先に再生され、反撃の演出が終わってから追加ターンが始まる(反撃の演出中は始まらない)
    [Test]
    public async Task RunAsync_反撃の後に追加ターンが始まる()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        _battle.GiveCounterStance(_battle.Enemies[0]);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 技
        Assert.AreEqual(2, _battle.Requests.Count, "前提: 技の次に反撃の要求が出ている");
        Assert.AreEqual("反撃", _battle.Requests[1].AbilityName);
        Assert.IsFalse(_battle.IsSelecting, "反撃の演出中は追加ターンが始まらない");
        _battle.State.NotifyHit(); // 反撃のヒット(終了はまだ)
        Assert.IsFalse(_battle.IsSelecting, "反撃のモーションが終わるまでは始まらない");
        _battle.State.NotifyMotionFinished();

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 追加ターンで使った技も通常の技と同じ扱いで、攻撃を受けた者は同じように反撃する(技 → 反撃 → 追加ターンの技 → 反撃)
    [Test]
    public async Task RunAsync_追加ターンで使った技にも反撃する()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        _battle.GiveCounterStance(_battle.Enemies[0]);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion(); // 技
        _battle.PlayMotion(); // 反撃
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 追加ターンの技

        CollectionAssert.AreEqual(
            new[] { ExtraTurnBattle.AttackName, "反撃", ExtraTurnBattle.AttackName, "反撃" },
            _battle.Requests.Select(r => r.AbilityName).ToArray());

        await _battle.StopAsync();
    }

    // 追加ターンの技への反撃が終わってから、手番の終わりへ進む(反撃の演出中は手番が終わらない)
    [Test]
    public async Task RunAsync_追加ターンの技への反撃が終わってから手番が終わる()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        _battle.GiveCounterStance(_battle.Enemies[0]);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion(); // 技
        _battle.PlayMotion(); // 反撃
        _battle.ConfirmAttack();
        _battle.PlayMotion(); // 追加ターンの技
        Assert.IsEmpty(_battle.Ended, "反撃の演出中は手番が終わらない");

        _battle.PlayMotion(); // 追加ターンの技への反撃

        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);
        Assert.IsFalse(_battle.IsSelecting, "さらなる追加ターンは無い");

        await _battle.StopAsync();
    }

    // 反撃で攻撃者(本人)が倒れたら、弱点を突いていても追加ターンにならない(手番は終わる)
    [Test]
    public async Task RunAsync_反撃で本人が倒れたら追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        _battle.GiveCounterStance(_battle.Enemies[0]);
        Weak(_battle.Enemies[0]);
        _battle.Actor.SetCurrentHp(10); // 反撃のダメージ(攻撃力25)で倒れる
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion(); // 技(弱点を突く)

        _battle.PlayMotion(); // 反撃(本人が倒れる)

        Assert.IsFalse(_battle.Actor.IsAlive, "前提: 反撃で本人が倒れているはず");
        Assert.IsFalse(_battle.IsSelecting);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);
        Assert.IsNull(_battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // 敵の手番でも、反撃で敵(本人)が倒れたら追加ターンにならない(2回目の技の要求は出ない)
    [Test]
    public async Task RunAsync_敵が反撃で倒れたら追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { PlayerActs = false, PlayerCount = 1 });
        _battle.GiveHelm(_battle.Actor);
        _battle.GiveCounterStance(_battle.Players[0]);
        Weak(_battle.Players[0]);
        _battle.Actor.SetCurrentHp(10);
        _battle.Start();

        _battle.PlayMotion(); // 敵の技
        _battle.PlayMotion(); // 反撃(敵が倒れる)

        Assert.IsFalse(_battle.Actor.IsAlive, "前提: 反撃で敵が倒れているはず");
        Assert.AreEqual(1, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // ---- 誘発トラップ ----

    // 絶対の大魔導士による誘発トラップが先に再生され、その後に追加ターンが始まる(誘発の要求が弱点の記録を下ろしても、追加ターンは得る)
    [Test]
    public async Task RunAsync_誘発トラップの後に追加ターンが始まる()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        _battle.GiveTrapTrigger(_battle.Actor);
        _battle.GiveTrap(_battle.Enemies[0], _battle.Actor, TrapName);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 技
        Assert.AreEqual(2, _battle.Requests.Count, "前提: 技の次に誘発トラップの要求が出ている");
        Assert.AreEqual(TrapName, _battle.Requests[1].AbilityName);
        Assert.IsFalse(_battle.IsSelecting, "誘発トラップの演出中は追加ターンが始まらない");
        _battle.PlayMotion(); // 誘発トラップ

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 誘発トラップ → 反撃 → 追加ターンの順に進む
    [Test]
    public async Task RunAsync_誘発トラップ_反撃_追加ターンの順に進む()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        _battle.GiveTrapTrigger(_battle.Actor);
        _battle.GiveTrap(_battle.Enemies[0], _battle.Actor, TrapName);
        _battle.GiveCounterStance(_battle.Enemies[0]);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 技
        _battle.PlayMotion(); // 誘発トラップ
        Assert.IsFalse(_battle.IsSelecting, "反撃の演出中は追加ターンが始まらない");
        _battle.PlayMotion(); // 反撃

        CollectionAssert.AreEqual(new[] { ExtraTurnBattle.AttackName, TrapName, "反撃" }, _battle.Requests.Select(r => r.AbilityName).ToArray());
        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 誘発トラップで反撃の持ち主(敵)が倒れたら、反撃は見送られ、追加ターンは始まる
    [Test]
    public async Task RunAsync_誘発トラップで反撃の持ち主が倒れたら反撃は見送り追加ターンは始まる()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { EnemyCount = 2 });
        _battle.GiveHelm(_battle.Actor);
        _battle.GiveTrapTrigger(_battle.Actor);
        _battle.GiveTrap(_battle.Enemies[0], _battle.Actor, TrapName, basePower: 500f);
        _battle.GiveCounterStance(_battle.Enemies[0]);
        Weak(_battle.Enemies[0]);
        _battle.Enemies[0].SetCurrentHp(100); // 弱点の技(60)では倒れず、誘発トラップで倒れる
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 技
        _battle.PlayMotion(); // 誘発トラップ(敵0が倒れる)

        Assert.IsFalse(_battle.Enemies[0].IsAlive, "前提: 誘発トラップで敵0が倒れているはず");
        CollectionAssert.AreEqual(new[] { ExtraTurnBattle.AttackName, TrapName }, _battle.Requests.Select(r => r.AbilityName).ToArray(), "倒れた持ち主の反撃は出ない");
        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // ---- HPストッパーの通知 ----

    // HPストッパーが発動したら、通知の表示が終わってから追加ターンが始まる(通知中は始まらず、手番の終わりも来ない)
    [Test]
    public async Task RunAsync_HPストッパーの通知が終わってから追加ターンが始まる()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Enemy0StopHp = 990 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 弱点の技でHPが990で止まり、ストッパーが発動する

        Assert.IsTrue(_battle.Enemies[0].HpStopper.HasActivated, "前提: ストッパーが発動しているはず");
        Assert.IsTrue(_battle.StopperNotice.IsPlaying.CurrentValue, "前提: 通知の表示待ち");
        Assert.IsFalse(_battle.IsSelecting, "通知の表示が終わるまで追加ターンは始まらない");
        Assert.IsEmpty(_battle.Ended);

        _battle.StopperNotice.NotifyNoticeFinished();

        Assert.IsTrue(_battle.IsSelecting);
        Assert.IsEmpty(_battle.Ended, "追加ターンの間は手番の終わりも来ない");

        await _battle.StopAsync();
    }

    // 追加ターンの技でも、HPストッパーの通知は通常の手番と同じに起き、通知が終わるまで手番の終わりは来ない
    [Test]
    public async Task RunAsync_追加ターンの技でもHPストッパーの通知を待ってから手番が終わる()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Enemy0StopHp = 930 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion(); // 1回目: HP 940(ストッパーはまだ)
        Assert.IsFalse(_battle.StopperNotice.IsPlaying.CurrentValue, "前提: 1回目の技ではまだ発動しない");
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 追加ターンの技: HPが930で止まり、ストッパーが発動する

        Assert.IsTrue(_battle.StopperNotice.IsPlaying.CurrentValue, "追加ターンの技でも通知が出る");
        Assert.IsEmpty(_battle.Ended, "通知の表示が終わるまで手番の終わりは来ない");

        _battle.StopperNotice.NotifyNoticeFinished();

        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // ---- 合計ダメージポップアップ ----

    // 終了時の合計ダメージポップアップが出ている間は追加ターンを始めず、消えてから始める(前のポップアップの上に一覧を出さない)
    [Test]
    public async Task RunAsync_合計ダメージポップアップが消えてから追加ターンが始まる()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { AttackCount = 3 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.TotalDamage.NotifySpawned(); // Viewが合計ダメージポップアップを出した状態(モーション終了の通知で出る)

        _battle.PlayMotion(hits: 3);

        Assert.IsFalse(_battle.IsSelecting, "ポップアップが消えるまで追加ターンは始まらない");

        _battle.TotalDamage.NotifyDisappeared();

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // ---- 部品 ----

    // 対象の火耐性を-0.5(弱点)にする
    static void Weak(CharacterStatus target) => WeaknessTestHelper.SetResistance(target, AttributeType.Fire, -0.5f);
}
