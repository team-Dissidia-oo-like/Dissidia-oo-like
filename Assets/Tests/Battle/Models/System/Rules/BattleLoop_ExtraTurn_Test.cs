using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

// 追加ターン: 三日月の兜を付けたキャラが敵の属性弱点を突くと、BattleLoop が同じ手番の続きとして行動処理をもう一度回すことの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/ターン進行.md(ゲームとしての仕様・全体の流れ・「気をつける点」)、システム/アビリティ実行.md「属性弱点」、
//       設計判断/ターン進行.md D-221(同じ手番の続き。手番の最初と終わりの処理は1回のまま。ゲージは触らない)・D-222(連鎖しない)・D-223(ExtraTurnActor)、
//       設計判断/アビリティ実行.md D-224・D-225(技のモーション終了直後に HasHitWeakness を読む)、設計判断/状態効果/個別効果.md D-226(兜の有無は技を選んだ時点で決める)
// 共通の前提・仮定は ExtraTurnBattle の冒頭コメントを参照。順序(反撃・誘発トラップ・HPストッパー・合計ダメージポップアップとの前後)は BattleLoop_ExtraTurnOrder_Test。
// 書かないこと: 同じヒットがクリティカルと弱点の両方に当たったときのポップアップの優先(設計書に記述が無い)
public class BattleLoop_ExtraTurn_Test
{
    ExtraTurnBattle _battle;

    [TearDown]
    public void TearDown() => _battle?.Dispose();

    // ---- 追加ターンが始まる条件 ----

    // 兜があり、弱点を突くと、技のモーションの後に同じキャラのアビリティ選択がもう一度始まる(追加ターン)
    [Test]
    public async Task RunAsync_兜があり弱点を突くと追加ターンでアビリティ選択が再開される()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        Assert.IsFalse(_battle.IsSelecting, "前提: 技を確定した直後は選択中ではない");

        _battle.PlayMotion();

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 追加ターンの間、ExtraTurnActor は行動している本人になる
    [Test]
    public async Task RunAsync_追加ターンの間ExtraTurnActorは本人になる()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        Assert.IsNull(_battle.TurnManager.ExtraTurnActor.CurrentValue, "前提: 最初の行動の間は追加ターンではない");
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.AreSame(_battle.Actor, _battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // 追加ターンでも、アビリティを選び直して使える(2回目の技の要求が出て、2回目のダメージもHPに反映される)
    [Test]
    public async Task RunAsync_追加ターンでアビリティを選び直して使える()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion();

        _battle.ConfirmAttack();
        _battle.PlayMotion();

        Assert.AreEqual(2, _battle.ActorAttackCount);
        Assert.AreEqual(ExtraTurnBattle.Hp - ExtraTurnBattle.WeakDamage * 2, _battle.Enemies[0].CurrentHp.CurrentValue);

        await _battle.StopAsync();
    }

    // 兜が無ければ、弱点を突いても追加ターンにならない(アビリティ選択は再開せず、手番が終わる)
    [Test]
    public async Task RunAsync_兜が無ければ弱点を突いても追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create();
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);
        Assert.IsNull(_battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // 兜があっても、弱点を突かなければ追加ターンにならない(耐性0の敵)
    [Test]
    public async Task RunAsync_兜があっても弱点を突かなければ追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // 耐性がちょうど0の属性は弱点ではないので、兜があっても追加ターンにならない(境界)
    [Test]
    public async Task RunAsync_耐性がちょうど0なら追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        WeaknessTestHelper.SetResistance(_battle.Enemies[0], AttributeType.Fire, 0f);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 別の属性だけが弱点でも、使った属性が弱点でなければ追加ターンにならない
    [Test]
    public async Task RunAsync_使った属性が弱点でなければ追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        WeaknessTestHelper.SetResistance(_battle.Enemies[0], AttributeType.Water, -0.5f);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 無属性の攻撃は、無属性の耐性が負でも弱点を突いたことにならず、兜があっても追加ターンにならない
    [Test]
    public async Task RunAsync_無属性の攻撃では追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Attribute = AttributeType.None });
        _battle.GiveHelm(_battle.Actor);
        WeaknessTestHelper.SetAllResistances(_battle.Enemies[0], -0.5f);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 味方への回復は、味方が弱点の属性でも弱点を突いたことにならず、追加ターンにならない
    [Test]
    public async Task RunAsync_味方への回復では追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Target = AbilityTarget.AllAlly, EffectType = AbilityEffectType.Heal });
        _battle.GiveHelm(_battle.Actor);
        foreach (var ally in _battle.Players)
        {
            Weak(ally);
        }
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 全体攻撃では、誰か1体だけが弱点でも追加ターンになる
    [Test]
    public async Task RunAsync_全体攻撃で1体だけ弱点でも追加ターンになる()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Target = AbilityTarget.All, EnemyCount = 3 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[2]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 多段ヒットでは、全ヒットが終わってから追加ターンになる(途中のヒットではまだ始まらない)
    [Test]
    public async Task RunAsync_多段ヒットは全ヒットが終わってから追加ターンになる()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { AttackCount = 3 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.State.NotifyHit();
        _battle.State.NotifyHit();
        Assert.IsFalse(_battle.IsSelecting, "全ヒットが終わるまでは始まらない");
        _battle.State.NotifyHit();
        _battle.State.NotifyMotionFinished();

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // ダメージが0のヒットでも、弱点を突いたことになり追加ターンになる
    [Test]
    public async Task RunAsync_ダメージが0のヒットでも追加ターンになる()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Enemies[0].Defense = 1000f;
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.AreEqual(ExtraTurnBattle.Hp, _battle.Enemies[0].CurrentHp.CurrentValue, "前提: ダメージが0のはず");
        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // ---- 兜の判定タイミング(D-226) ----

    // 憑依斬のように、技が自分に兜を付けるときは、その技で弱点を突いても追加ターンにならない(付与の前に判定する)
    [Test]
    public async Task RunAsync_技が付ける兜ではその技では追加ターンにならない()
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Ability = ability });
        ability.TriggeredBuffs = new BuffDataAsset[] { _battle.CreateHelm() };
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsTrue(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 技で兜が付いているはず");
        Assert.IsFalse(_battle.IsSelecting);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // 技を選んだ時点で兜が付いていれば、技の途中の追加効果で兜が外れても追加ターンになる(選んだ時点で決める)
    [Test]
    public async Task RunAsync_技の途中で兜が外れても追加ターンになる()
    {
        var ability = ScriptableObject.CreateInstance<HelmRemovingAbilityDataAsset>();
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Ability = ability });
        ability.Helm = _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 追加効果で兜が外れているはず");
        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // ---- 連鎖しない ----

    // 追加ターンの技がまた弱点を突いても、さらなる追加ターンにはならない(手番が終わる)
    [Test]
    public async Task RunAsync_追加ターンで弱点を突いてもさらに追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting, "3回目のアビリティ選択は始まらない");
        Assert.AreEqual(2, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);
        Assert.IsNull(_battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // ---- 同じ手番の続き: ゲージ・行動順・手番の終わり ----

    // 追加ターンの間は手番の終わりを迎えない(EndTurn が呼ばれず、先読みも更新されない)
    [Test]
    public async Task RunAsync_追加ターンの間は手番の終わりを迎えない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        var upcomingDuringFirstAction = _battle.TurnManager.UpcomingTurns.CurrentValue;
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsTrue(_battle.IsSelecting, "前提: 追加ターンが始まっている");
        Assert.IsEmpty(_battle.Ended);
        Assert.AreSame(upcomingDuringFirstAction, _battle.TurnManager.UpcomingTurns.CurrentValue);

        await _battle.StopAsync();
    }

    // 追加ターンはゲージに触らない: 全キャラの NextTurnCount が、最初の行動の間と追加ターンの間で変わらない
    [Test]
    public async Task RunAsync_追加ターンは全員のゲージに触らない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        var all = _battle.Players.Concat(_battle.Enemies).ToList();
        var gaugeDuringFirstAction = all.Select(c => c.NextTurnCount).ToArray();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsTrue(_battle.IsSelecting, "前提: 追加ターンが始まっている");
        CollectionAssert.AreEqual(gaugeDuringFirstAction, all.Select(c => c.NextTurnCount).ToArray());

        await _battle.StopAsync();
    }

    // 追加ターンが終わると、手番の終わり(EndTurn)が本人に対して1回だけ来て、先読みが更新され、ExtraTurnActor が戻る
    [Test]
    public async Task RunAsync_追加ターンの後に手番の終わりが1回だけ来る()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        var upcomingBefore = _battle.TurnManager.UpcomingTurns.CurrentValue;
        _battle.ConfirmAttack();
        _battle.PlayMotion();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);
        Assert.AreNotSame(upcomingBefore, _battle.TurnManager.UpcomingTurns.CurrentValue);
        Assert.IsNull(_battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // 追加ターンでは持続ターンが減らない: 兜(持続2)は追加ターンの間2のまま、手番の終わりで1回だけ減って1になる
    [Test]
    public async Task RunAsync_追加ターンでは持続ターンが減らず手番の終わりで1回だけ減る()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor, duration: 2);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion();
        Assert.AreEqual(2, HelmRemainingTurns(), "追加ターンの間は減らない");
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.AreEqual(1, HelmRemainingTurns(), "手番の終わりで1回だけ減る");

        await _battle.StopAsync();
    }

    // 追加ターンではボルテージ(行動終了時に増える特殊パラメータ)を数えない: 追加ターンの間は初期値のまま、手番の終わりで+1だけ
    [Test]
    public async Task RunAsync_追加ターンではボルテージを数えず手番の終わりで1回だけ増える()
    {
        var voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        voltage.InitialValue = 1;
        voltage.MaxValue = 10;
        voltage.IncrementOnOwnTurnEnd = 1;
        try
        {
            _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { ActorParameter = voltage });
            _battle.GiveHelm(_battle.Actor);
            Weak(_battle.Enemies[0]);
            _battle.Start();
            _battle.ConfirmAttack();
            _battle.PlayMotion();
            Assert.AreEqual(1, _battle.SpecialParameterManager.GetValue(_battle.Actor.Id, voltage), "追加ターンの間は増えない");
            _battle.ConfirmAttack();

            _battle.PlayMotion();

            Assert.AreEqual(2, _battle.SpecialParameterManager.GetValue(_battle.Actor.Id, voltage), "手番の終わりで1回だけ増える");

            await _battle.StopAsync();
        }
        finally
        {
            Object.DestroyImmediate(voltage);
        }
    }

    // ---- 手番の最初の処理を通さない ----

    // 手番の最初に発動するトラップは、追加ターンの最初には発動しない(トラップの要求は手番に1回だけ)
    [Test]
    public async Task RunAsync_追加ターンの最初にトラップは発動しない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.GiveTrap(_battle.Actor, _battle.Enemies[0], "（トラップ）サンダークレイモア");
        _battle.Start();
        Assert.AreEqual(1, _battle.Requests.Count, "前提: 手番の最初にトラップの要求が出ている");
        _battle.PlayMotion();
        _battle.ConfirmAttack();
        _battle.PlayMotion();
        Assert.IsTrue(_battle.IsSelecting, "前提: 追加ターンが始まっている");
        Assert.AreEqual(2, _battle.Requests.Count, "追加ターンの開始でトラップの要求は増えない");

        _battle.ConfirmAttack();

        Assert.AreEqual(3, _battle.Requests.Count);
        Assert.AreEqual(1, _battle.Requests.Count(r => r.AbilityName == "（トラップ）サンダークレイモア"));
        Assert.AreEqual(2, _battle.ActorAttackCount);

        await _battle.StopAsync();
    }

    // 手番の最初に回復する風の恵みも、追加ターンの最初には回復しない(回復の要求は手番に1回だけ)
    [Test]
    public async Task RunAsync_追加ターンの最初に風の恵みは回復しない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.GiveTurnStartHeal(_battle.Actor, _battle.Players[1]);
        _battle.Actor.SetCurrentHp(500);
        _battle.Start();
        Assert.AreEqual(1, _battle.Requests.Count, "前提: 手番の最初に回復の要求が出ている");
        Assert.AreNotEqual(ExtraTurnBattle.AttackName, _battle.Requests[0].AbilityName, "前提: 最初の要求は技ではなく回復");
        _battle.PlayMotion();
        _battle.ConfirmAttack();
        _battle.PlayMotion();
        Assert.IsTrue(_battle.IsSelecting, "前提: 追加ターンが始まっている");

        _battle.ConfirmAttack();

        Assert.AreEqual(3, _battle.Requests.Count, "回復1 + 技2 のはず");
        Assert.AreEqual(2, _battle.ActorAttackCount);

        await _battle.StopAsync();
    }

    // ---- 敵の手番 ----

    // 敵が兜を付けて弱点を突くと、敵の追加ターンになる(AIが選び直して2回目の技の要求が出る)
    [Test]
    public async Task RunAsync_敵も兜を付けて弱点を突くと追加ターンになる()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { PlayerActs = false, PlayerCount = 1 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Players[0]);
        _battle.Start();
        Assert.AreEqual(1, _battle.ActorAttackCount, "前提: 最初の技の要求が出ている");

        _battle.PlayMotion();

        Assert.AreEqual(2, _battle.ActorAttackCount);
        Assert.AreSame(_battle.Actor, _battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // 敵の追加ターンでも連鎖しない: 2回目の技がまた弱点を突いても3回目の技は出ず、手番の終わりが1回来る
    [Test]
    public async Task RunAsync_敵の追加ターンでも連鎖しない()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { PlayerActs = false, PlayerCount = 1 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Players[0]);
        _battle.Start();
        _battle.PlayMotion();

        _battle.PlayMotion();

        Assert.AreEqual(2, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // 敵に兜が無ければ、弱点を突いても追加ターンにならない
    [Test]
    public async Task RunAsync_敵に兜が無ければ追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { PlayerActs = false, PlayerCount = 1 });
        Weak(_battle.Players[0]);
        _battle.Start();

        _battle.PlayMotion();

        Assert.AreEqual(1, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // ---- 追加ターンにならない: 本人が倒れた・戦闘が決着した ----

    // 弱点を突いた技で最後の敵を倒して戦闘が決着したら、追加ターンは始まらない
    [Test]
    public async Task RunAsync_最後の敵を倒して決着したら追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Enemies[0].SetCurrentHp(ExtraTurnBattle.WeakDamage);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.Enemies[0].IsAlive, "前提: 最後の敵が倒れているはず");
        Assert.IsFalse(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 敵が1体倒れても、まだ敵が残っていれば追加ターンになる(決着していない)
    [Test]
    public async Task RunAsync_敵が1体倒れても残っていれば追加ターンになる()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { EnemyCount = 2 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Enemies[0].SetCurrentHp(ExtraTurnBattle.WeakDamage);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.Enemies[0].IsAlive, "前提: 敵0が倒れているはず");
        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 敵の手番でも、弱点を突いた技で最後の味方を倒して決着したら、追加ターンにならない
    [Test]
    public async Task RunAsync_敵の技で全滅させたら追加ターンにならない()
    {
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { PlayerActs = false, PlayerCount = 1 });
        _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Players[0]);
        _battle.Players[0].SetCurrentHp(ExtraTurnBattle.WeakDamage);
        _battle.Start();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.Players[0].IsAlive, "前提: 味方が全滅しているはず");
        Assert.AreEqual(1, _battle.ActorAttackCount);

        await _battle.StopAsync();
    }

    // ---- 部品 ----

    // 対象の火耐性を-0.5(弱点)にする
    static void Weak(CharacterStatus target) => WeaknessTestHelper.SetResistance(target, AttributeType.Fire, -0.5f);

    int HelmRemainingTurns() =>
        _battle.Manager.GetActiveEffects(_battle.Actor.Id).Single(e => e.Asset is ExtraTurnOnWeaknessBuffDataAsset).RemainingTurns;

    // 追加効果で使用者の兜を外すテスト用アビリティ
    class HelmRemovingAbilityDataAsset : AbilityDataAsset
    {
        public StatusEffectDataAsset Helm;

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            statusEffectManager.TryRemoveEffect(userId, Helm);
        }
    }
}
