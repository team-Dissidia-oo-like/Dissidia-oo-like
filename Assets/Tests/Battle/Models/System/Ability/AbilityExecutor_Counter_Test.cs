using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// 反撃の予約: AbilityExecutor.Execute が、技を選んだ時点で「誰が誰に反撃するか」を戻り値の予約(Counters)に入れることの検証。
// 根拠: Spec-Documents(ticket/333、PR #79) システム/アビリティ実行.md「反撃（カウンター）」の「起きる条件」・全体の流れ・登場クラス
//       AbilityExecutor/AbilityReservations/CounterReservation、設計判断/アビリティ実行.md D-227(技を選んだ時点・付与より前に予約)・
//       D-228(攻撃を受けた=相手チームの攻撃回数1以上の技の、かばった後の対象に入ったか。ダメージ量・ヒット数は問わず1回)・D-188(かばう)
// 仮定は CounterBattleFixture の冒頭コメントを参照。
// 今回の範囲外(別チケットのブランチを統合してから扱う): 誘発トラップ(ticket-324)の予約、追加ターン(ticket-315)、使用回数(ticket-334)、クリティカル(ticket-314)
public class AbilityExecutor_Counter_Test
{
    CounterBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _enemy;   // 攻撃する側
    CharacterStatus _knight;  // 反撃の構えを持つ味方(味方0)
    CharacterStatus _ally1;   // 味方1
    CharacterStatus _ally2;   // 味方2

    [SetUp]
    public void SetUp()
    {
        _f = CounterBattleFixture.Create(playerCount: 3, enemyCount: 2);
        _state = new AbilityMotionState();
        _enemy = _f.Enemies[0];
        _knight = _f.Players[0];
        _ally1 = _f.Players[1];
        _ally2 = _f.Players[2];
        _f.Inner.AssertParticipants(_enemy, _knight, _ally1, _ally2, _f.Enemies[1]);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- 起きる条件 ----

    // 反撃の構えを持つ味方が敵の単体攻撃を受けると、反撃の予約が1件入る(反撃する者・攻撃者・反撃のアビリティが正しい)
    [Test]
    public void Execute_構えを持つ者が敵の単体攻撃を受けると反撃が予約される()
    {
        var counterAbility = _f.Assets.CreateCounterAbility();
        _f.GiveCounterStance(_knight, counterAbility);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.Single), _enemy, _state, _knight);

        var counter = reservations.Counters.Single();
        Assert.AreSame(_knight, counter.Counterer);
        Assert.AreSame(_enemy, counter.Attacker);
        Assert.AreSame(counterAbility, counter.Ability);
    }

    // 構えを持たない味方が攻撃を受けても、予約は空
    [Test]
    public void Execute_構えを持たない者が攻撃を受けても反撃は予約されない()
    {
        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.Single), _enemy, _state, _knight);

        Assert.AreEqual(0, reservations.Counters.Count);
    }

    // 構えを持つ味方が狙われなかった(別の味方が狙われた)ときは、予約されない
    [Test]
    public void Execute_構えを持つ者が狙われなければ反撃は予約されない()
    {
        _f.GiveCounterStance(_knight);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.Single), _enemy, _state, _ally1);

        Assert.AreEqual(0, reservations.Counters.Count);
    }

    // ダメージが0でも「攻撃を受けた」ことになり、予約される(守備力が高く元から0ダメージ)
    [Test]
    public void Execute_ダメージが0でも反撃が予約される()
    {
        _f.GiveCounterStance(_knight);
        _knight.Defense = 1000f;

        var (reservations, request) = _f.Execute(_f.CreateAttack(AbilityTarget.Single, power: 10f), _enemy, _state, _knight);

        Assert.AreEqual(0, ReductionBattleFixture.DamageOf(request, 0, _knight), "前提: ダメージが0のはず");
        Assert.AreEqual(1, reservations.Counters.Count);
    }

    // ヒットが1回でも3回でも、反撃は技1回につき持ち主ごとに1回(1件)
    [TestCase(1)]
    [TestCase(3)]
    public void Execute_ヒット数によらず反撃は1件だけ予約される(int attackCount)
    {
        _f.GiveCounterStance(_knight);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.Single, attackCount: attackCount), _enemy, _state, _knight);

        Assert.AreEqual(1, reservations.Counters.Count);
    }

    // 全体攻撃では、構えを持つ当たった全員が反撃する(持たない者は入らず、並び順は対象の並び順)
    [Test]
    public void Execute_全体攻撃では構えを持つ当たった全員ぶんが対象の並び順に予約される()
    {
        _f.GiveCounterStance(_knight);
        _f.GiveCounterStance(_ally2);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.All), _enemy, _state);

        CollectionAssert.AreEqual(new[] { _knight, _ally2 }, reservations.Counters.Select(c => c.Counterer).ToArray());
        Assert.IsTrue(reservations.Counters.All(c => c.Attacker == _enemy));
    }

    // 全体攻撃でも、多段ヒットなら持ち主ごとに1件ずつ(ヒット数ぶん増えない)
    [Test]
    public void Execute_全体攻撃の多段ヒットでも持ち主ごとに1件()
    {
        _f.GiveCounterStance(_knight);
        _f.GiveCounterStance(_ally1);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.All, attackCount: 3), _enemy, _state);

        Assert.AreEqual(2, reservations.Counters.Count);
    }

    // 戦闘不能の味方は全体攻撃の対象に入らないので、構えが残っていても予約されない
    [Test]
    public void Execute_倒れている味方は全体攻撃でも予約されない()
    {
        _f.GiveCounterStance(_knight);
        _f.GiveCounterStance(_ally1);
        _ally1.SetCurrentHp(0);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.All), _enemy, _state);

        CollectionAssert.AreEqual(new[] { _knight }, reservations.Counters.Select(c => c.Counterer).ToArray());
    }

    // 敵が反撃の構えを持つ場合も、味方の攻撃を受けると同じ仕組みで反撃が予約される(チームを問わない)
    [Test]
    public void Execute_敵が構えを持つ場合も味方の攻撃で反撃が予約される()
    {
        _f.GiveCounterStance(_enemy);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.Single), _knight, _state, _enemy);

        var counter = reservations.Counters.Single();
        Assert.AreSame(_enemy, counter.Counterer);
        Assert.AreSame(_knight, counter.Attacker);
    }

    // ---- 起きない条件 ----

    // 味方への回復は、同じチームなので反撃の起点にならない(構えを持つ味方への単体回復)
    [Test]
    public void Execute_味方への単体回復では反撃は予約されない()
    {
        _f.GiveCounterStance(_knight);
        var heal = _f.CreateAttack(AbilityTarget.SingleAlly);
        heal.EffectType = AbilityEffectType.Heal;

        var (reservations, _) = _f.Execute(heal, _ally1, _state, _knight);

        Assert.AreEqual(0, reservations.Counters.Count);
    }

    // 味方全体への技(回復)でも、自分と同じチームには反撃しない
    [Test]
    public void Execute_味方全体への回復では反撃は予約されない()
    {
        _f.GiveCounterStance(_knight);
        _f.GiveCounterStance(_ally2);
        var heal = _f.CreateAttack(AbilityTarget.AllAlly);
        heal.EffectType = AbilityEffectType.Heal;

        var (reservations, _) = _f.Execute(heal, _ally1, _state);

        Assert.AreEqual(0, reservations.Counters.Count);
    }

    // 敵が敵の味方(自分のチーム)を対象にした技でも、構えを持つ敵の反撃は起きない
    [Test]
    public void Execute_敵が敵の味方に使った技では反撃は予約されない()
    {
        _f.GiveCounterStance(_f.Enemies[1]);
        var heal = _f.CreateAttack(AbilityTarget.SingleAlly);
        heal.EffectType = AbilityEffectType.Heal;

        var (reservations, _) = _f.Execute(heal, _enemy, _state, _f.Enemies[1]);

        Assert.AreEqual(0, reservations.Counters.Count);
    }

    // 攻撃回数0の技(相手チームが対象でも)では、反撃の起点にならない
    [Test]
    public void Execute_攻撃回数0の技では反撃は予約されない()
    {
        _f.GiveCounterStance(_knight);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.Single, attackCount: 0), _enemy, _state, _knight);

        Assert.AreEqual(0, reservations.Counters.Count);
    }

    // ---- かばう ----

    // かばわれたときは、攻撃を受けるかばうキャラ(騎士)だけが反撃し、かばわれた味方は(構えを持っていても)反撃しない
    [Test]
    public void Execute_かばわれたときはかばうキャラだけが反撃する()
    {
        // 味方1(かばわれる側)も、騎士(かばう側)も構えを持つ
        _f.GiveCounterStance(_ally1);
        _f.GiveCounterStance(_knight);
        _f.GiveCover(covered: _ally1, coverer: _knight);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.Single), _enemy, _state, _ally1);

        var counter = reservations.Counters.Single();
        Assert.AreSame(_knight, counter.Counterer);
        Assert.AreSame(_enemy, counter.Attacker);
    }

    // かばうキャラが構えを持たず、かばわれた味方だけが構えを持つ場合、攻撃を受けていないので誰も反撃しない
    [Test]
    public void Execute_かばわれた味方だけが構えを持っていても反撃は予約されない()
    {
        _f.GiveCounterStance(_ally1);
        _f.GiveCover(covered: _ally1, coverer: _knight);

        var (reservations, _) = _f.Execute(_f.CreateAttack(AbilityTarget.Single), _enemy, _state, _ally1);

        Assert.AreEqual(0, reservations.Counters.Count);
    }

    // ---- 技を選んだ時点で決まる ----

    // 技の追加効果で対象の構えが外れても、予約は技を選んだ時点のまま残る(モーション終了で追加効果が発動した後も同じ)
    [Test]
    public void Execute_技の途中で構えが外れても予約は残る()
    {
        var stance = _f.GiveCounterStance(_knight);
        var ability = _f.Assets.Track(UnityEngine.ScriptableObject.CreateInstance<StanceRemovingAbilityDataAsset>());
        ability.Name = "構えを剥がす技";
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        ability.StanceToRemove = stance;

        var (reservations, _) = _f.Execute(ability, _enemy, _state, _knight);
        _state.NotifyHit();
        _state.NotifyMotionFinished(); // 追加効果が発動し、構えが外れる

        Assert.IsFalse(_f.Inner.Has(_knight, stance), "前提: 技の途中(追加効果)で構えが外れているはず");
        var counter = reservations.Counters.Single();
        Assert.AreSame(_knight, counter.Counterer);
    }

    // 予約を取ることでモーション要求は増減しない(攻撃者の技の要求が1件だけ出る)
    [Test]
    public void Execute_予約を取っても攻撃者の技の要求は1件だけ()
    {
        _f.GiveCounterStance(_knight);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = _state.OnMotionRequested.Subscribe(requests.Add);

        AbilityExecutor.Execute(
            _f.CreateAttack(AbilityTarget.Single), _enemy, _f.Inner.Characters, _f.Manager, _f.Inner.SpecialParameterManager,
            _f.Inner.TurnOrderCalculator, _state, _knight);

        Assert.AreEqual(1, requests.Count);
        Assert.AreEqual(_enemy.Id, requests[0].ActorId);
    }

    // 追加効果で対象の構えを外すテスト用アビリティ(対象ごとではなく1回だけ呼ばれる追加効果で、構えを外す)
    class StanceRemovingAbilityDataAsset : AbilityDataAsset
    {
        public StatusEffectDataAsset StanceToRemove;

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            foreach (var targetId in targetIds)
            {
                statusEffectManager.TryRemoveEffect(targetId, StanceToRemove);
            }
        }
    }
}
