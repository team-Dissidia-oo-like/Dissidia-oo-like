using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

// AbilityExecutor.Execute が、追撃するか(HasFollowUp)を予約に入れて返すこと、および追撃として呼ばれた実行(isFollowUp)で
// 何を通し何を通さないかの検証(ticket-387)。
// 根拠: Spec-Documents システム/アビリティ実行.md「バフによる追撃（もう一度発動）」・登場クラス表(AbilityExecutor・AbilityReservations)、
//       設計判断/アビリティ実行.md D-256(2回目ももう一度 Execute を通す)・D-257(HasFollowUp は すり替わりの後・TriggeredBuffs の付与より前に読み、
//       戻り値の AbilityReservations.HasFollowUp に入れる。isFollowUp の実行は常にfalse)・
//       D-258(isFollowUp の実行は、反撃・誘発トラップの予約を取らず空で返し、使用回数の消費・大地の魔力の確認と解除・行動負荷の戻しも通さない。
//       かばう・クリティカル・弱点・バフ/デバフの付与・追加効果は2回目でも通常どおり起きる)
// 設計書から決めきれず、こう仮定した点:
// - Execute は isFollowUp という名前の省略可能な bool 引数を持つ(省略=false=通常の実行)。ここでは名前付き引数で渡す
// - AbilityReservations.HasFollowUp は bool のプロパティ(またはフィールド)
// - FollowUpAbilityDataAsset.RequiredBuff は BuffDataAsset 型の public フィールド
// キャラは CriticalBattleFixture(本物の CharacterStatus。HP1000・守備0・耐性なし)。使用者の攻撃力20・威力20。
// ダメージの値はダメージ式(D-254・D-255など)に左右されるため、リテラルでは比べず、同じ条件で実際に計算された値と比べる。
// クリティカル率を上げる効果を付けないテストでは乱数を引かない(引いたら CriticalRollSource がテストを失敗させる)。
public class AbilityExecutor_FollowUp_Test
{
    CriticalBattleFixture _f;
    CounterAssets _counters;
    AbilityMotionState _state;
    CharacterStatus _user;    // 盗賊(味方0)
    CharacterStatus _ally;    // 味方1
    CharacterStatus _target;  // 敵0
    BuffDataAsset _gunner;    // 追撃に必要なバフ(天性の銃使い相当。クリティカル率は上げない)

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 2, enemyCount: 2);
        _counters = new CounterAssets();
        _state = new AbilityMotionState();
        _user = _f.Players[0];
        _ally = _f.Players[1];
        _target = _f.Enemies[0];
        foreach (var character in _f.Characters)
        {
            character.Attack = CriticalBattleFixture.UserAttack;
        }
        _gunner = CreateBuff("天性の銃使い（テスト用）");
        _f.Base.AssertParticipants(_user, _ally, _target);
    }

    [TearDown]
    public void TearDown()
    {
        _counters.Dispose();
        _f.Dispose();
    }

    // ---- 追撃するか(予約の HasFollowUp) ----

    // 使用者が RequiredBuff をまとっていれば、予約の HasFollowUp がtrueで返る
    [Test]
    public void Execute_RequiredBuffをまとっていれば予約のHasFollowUpがtrue()
    {
        var ability = CreateFollowUp();
        _f.Give(_user, _gunner);

        var (reservations, _) = Run(ability, _user, _target);

        Assert.IsTrue(reservations.HasFollowUp);
    }

    // 使用者が RequiredBuff をまとっていなければ、予約の HasFollowUp はfalse
    [Test]
    public void Execute_RequiredBuffが無ければ予約のHasFollowUpはfalse()
    {
        var ability = CreateFollowUp();

        var (reservations, _) = Run(ability, _user, _target);

        Assert.IsFalse(reservations.HasFollowUp);
    }

    // 追撃を持たない土台のアビリティは、使用者がどんなバフをまとっていても HasFollowUp はfalse
    [Test]
    public void Execute_土台のアビリティは予約のHasFollowUpがfalse()
    {
        var ability = _f.CreateSingleAbility();
        _f.Give(_user, _gunner);

        var (reservations, _) = Run(ability, _user, _target);

        Assert.IsFalse(reservations.HasFollowUp);
    }

    // 追撃からは追撃しない: isFollowUp で呼ぶと、RequiredBuff をまとっていても HasFollowUp はfalse
    [Test]
    public void Execute_isFollowUpで呼ぶとRequiredBuffをまとっていてもHasFollowUpはfalse()
    {
        var ability = CreateFollowUp();
        _f.Give(_user, _gunner);

        var (reservations, _) = Run(ability, _user, _target, isFollowUp: true);

        Assert.IsFalse(reservations.HasFollowUp);
    }

    // 追撃するかは TriggeredBuffs の付与より前に決まる: 技が自分で RequiredBuff を付けても、その技では追撃しない
    [Test]
    public void Execute_技が自分で付けるRequiredBuffではその技は追撃しない()
    {
        var ability = CreateFollowUp();
        ability.TriggeredBuffs = new[] { _gunner };

        var (reservations, _) = Run(ability, _user, _target);

        Assert.IsTrue(_f.Base.Has(_user, _gunner), "前提: 技を使った後には RequiredBuff が付いているはず");
        Assert.IsFalse(reservations.HasFollowUp);
    }

    // 追撃するかはすり替わり先で決まる: すり替わり先が FollowUpAbilityDataAsset で RequiredBuff を満たしていれば HasFollowUp がtrue
    [Test]
    public void Execute_すり替わり先が追撃を持てばHasFollowUpがtrue()
    {
        var kago = CreateBuff("加護（テスト用）");
        var followUp = CreateFollowUp();
        var variant = _f.Track(ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>());
        variant.Name = "すり替わる技";
        variant.Target = AbilityTarget.Single;
        variant.Variants = new List<BuffVariantAbilityDataAsset.Variant>
        {
            new BuffVariantAbilityDataAsset.Variant { RequiredBuff = kago, Ability = followUp },
        };
        _f.Give(_user, kago);
        _f.Give(_user, _gunner);

        var (reservations, _) = Run(variant, _user, _target);

        Assert.IsTrue(reservations.HasFollowUp);
    }

    // ---- 追撃の実行(isFollowUp)で通さないもの ----

    // 行動負荷の戻しは1回目だけ: isFollowUp で軽いアビリティを使っても、使用者のゲージは戻らない
    [Test]
    public void Execute_isFollowUpでは行動負荷によるゲージの戻しが無い()
    {
        var ability = CreateFollowUp();
        ability.ActionLoad = ActionLoad.Light;
        _f.Give(_user, _gunner);
        _user.NextTurnCount = 10f;

        Run(ability, _user, _target, isFollowUp: true);

        Assert.AreEqual(10f, _user.NextTurnCount, 0.001f);
    }

    // 対照: 通常の実行では、軽いアビリティを使うと使用者のゲージが戻る(上のテストが空振りしていないことの確認)
    [Test]
    public void Execute_通常の実行では行動負荷によるゲージの戻しがある()
    {
        var ability = CreateFollowUp();
        ability.ActionLoad = ActionLoad.Light;
        _f.Give(_user, _gunner);
        _user.NextTurnCount = 10f;

        Run(ability, _user, _target);

        Assert.AreNotEqual(10f, _user.NextTurnCount);
    }

    // 使用回数は1回目だけ消費する: isFollowUp の実行では残り回数が減らない(3のまま)
    [Test]
    public void Execute_isFollowUpでは使用回数を消費しない()
    {
        var ability = CreateFollowUp();
        ability.MaxUses = 3;
        _f.Give(_user, _gunner);
        var useManager = new AbilityUseManager();

        Run(ability, _user, _target, isFollowUp: true, useManager: useManager);

        Assert.AreEqual(3, useManager.GetRemaining(_user.Id, ability));
    }

    // 対照: 通常の実行では残り回数が1減る(3 → 2)
    [Test]
    public void Execute_通常の実行では使用回数を消費する()
    {
        var ability = CreateFollowUp();
        ability.MaxUses = 3;
        _f.Give(_user, _gunner);
        var useManager = new AbilityUseManager();

        Run(ability, _user, _target, useManager: useManager);

        Assert.AreEqual(2, useManager.GetRemaining(_user.Id, ability));
    }

    // 大地の魔力(次の1回)は1回目だけに効く: isFollowUp の実行では大地の魔力が解除されず残る
    [Test]
    public void Execute_isFollowUpでは大地の魔力が解除されない()
    {
        var ability = CreateFollowUp();
        var earth = CreateEarthPower();
        _f.Give(_user, _gunner);
        _f.Give(_user, earth);

        Run(ability, _user, _target, isFollowUp: true, useManager: new AbilityUseManager());

        Assert.IsTrue(_f.Base.Has(_user, earth));
    }

    // 大地の魔力の倍率も isFollowUp の実行には掛からない: 1発のダメージは、同じ条件で大地の魔力が無いときの isFollowUp の1発と等しい
    // (倍率は差がはっきり出るよう2倍にしている。掛かっていれば2倍前後になり等しくならない)
    [Test]
    public void Execute_isFollowUpでは大地の魔力の倍率が掛からない()
    {
        var ability = CreateFollowUp(attackCount: 1);
        _f.Give(_user, _gunner);
        var (_, baseline) = Run(ability, _user, _target, isFollowUp: true, useManager: new AbilityUseManager());
        var baselineDamage = CriticalBattleFixture.HitOf(baseline, 0, _target).Damage;
        Assert.That(baselineDamage, Is.GreaterThan(0), "前提: 比べる相手の1発のダメージが0では倍率の差が出ない");
        _state = new AbilityMotionState();
        _f.Give(_user, CreateEarthPower(multiplier: 2f));

        var (_, request) = Run(ability, _user, _target, isFollowUp: true, useManager: new AbilityUseManager());

        Assert.AreEqual(baselineDamage, CriticalBattleFixture.HitOf(request, 0, _target).Damage);
    }

    // isFollowUp の実行では反撃の予約を取らない: 反撃の構えを持つ相手を撃っても、予約の Counters は空
    [Test]
    public void Execute_isFollowUpでは反撃の予約を取らない()
    {
        var ability = CreateFollowUp();
        _f.Give(_user, _gunner);
        GiveCounterStance(_target);

        var (reservations, _) = Run(ability, _user, _target, isFollowUp: true);

        Assert.IsEmpty(reservations.Counters);
    }

    // 対照: 通常の実行では、反撃の構えを持つ相手を撃つと反撃の予約が1件入る
    [Test]
    public void Execute_通常の実行では反撃の予約を取る()
    {
        var ability = CreateFollowUp();
        _f.Give(_user, _gunner);
        GiveCounterStance(_target);

        var (reservations, _) = Run(ability, _user, _target);

        Assert.AreEqual(1, reservations.Counters.Count);
    }

    // isFollowUp の実行では誘発トラップの予約を取らない: 絶対の大魔導士を持つ使用者がトラップ付きの相手を撃っても、予約の TrapTriggers は空
    [Test]
    public void Execute_isFollowUpでは誘発トラップの予約を取らない()
    {
        var ability = CreateFollowUp();
        _f.Give(_user, _gunner);
        _f.Give(_user, CreateTrapTriggerBuff());
        _f.Give(_target, _f.Base.CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, 10f, 0.5f), _ally);

        var (reservations, _) = Run(ability, _user, _target, isFollowUp: true);

        Assert.IsEmpty(reservations.TrapTriggers);
    }

    // 対照: 通常の実行では、絶対の大魔導士を持つ使用者がトラップ付きの相手を撃つと誘発の予約が1件入る
    [Test]
    public void Execute_通常の実行では誘発トラップの予約を取る()
    {
        var ability = CreateFollowUp();
        _f.Give(_user, _gunner);
        _f.Give(_user, CreateTrapTriggerBuff());
        _f.Give(_target, _f.Base.CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, 10f, 0.5f), _ally);

        var (reservations, _) = Run(ability, _user, _target);

        Assert.AreEqual(1, reservations.TrapTriggers.Count);
    }

    // ---- 追撃の実行(isFollowUp)でも通常どおり起きるもの ----

    // 2回目も同じ技としてモーションを要求する: 名前・ステート名は1回目と同じ(表示名は変わらない)
    [Test]
    public void Execute_isFollowUpでも同じ名前とステートでモーションを要求する()
    {
        var ability = CreateFollowUp();
        _f.Give(_user, _gunner);

        var (_, request) = Run(ability, _user, _target, isFollowUp: true);

        Assert.AreEqual("2-アクアバレット", request.AbilityName);
        Assert.AreEqual("AquaBullet", request.MotionStateName);
    }

    // 2回目も同じ攻撃回数(3ヒット)
    [Test]
    public void Execute_isFollowUpでも同じ攻撃回数になる()
    {
        var ability = CreateFollowUp(attackCount: 3);
        _f.Give(_user, _gunner);

        var (_, request) = Run(ability, _user, _target, isFollowUp: true);

        Assert.AreEqual(3, request.Hits.Count);
    }

    // 2回目も選んだ相手を狙う(狙う相手は渡した selectedTarget)
    [Test]
    public void Execute_isFollowUpでも選んだ相手を狙う()
    {
        var ability = CreateFollowUp();
        _f.Give(_user, _gunner);

        var (_, request) = Run(ability, _user, _target, isFollowUp: true);

        Assert.AreSame(_target, request.FocusTarget);
    }

    // 2回目でもアビリティ自身のバフ(TriggeredBuffs)は付く
    [Test]
    public void Execute_isFollowUpでもTriggeredBuffsが付く()
    {
        var ability = CreateFollowUp();
        var selfBuff = CreateBuff("自分に付くバフ（テスト用）");
        ability.TriggeredBuffs = new[] { selfBuff };
        _f.Give(_user, _gunner);

        Run(ability, _user, _target, isFollowUp: true);

        Assert.IsTrue(_f.Base.Has(_user, selfBuff));
    }

    // 2回目でもアビリティ自身のデバフ(TriggeredDebuffs)は対象に付く
    [Test]
    public void Execute_isFollowUpでもTriggeredDebuffsが対象に付く()
    {
        var ability = CreateFollowUp();
        var debuff = _f.Base.CreateDebuff("毒（テスト用）");
        AbilityUseTestFixture.EnsureStatusEffectId(debuff);
        ability.TriggeredDebuffs = new[] { debuff };
        _f.Give(_user, _gunner);

        Run(ability, _user, _target, isFollowUp: true);

        Assert.IsTrue(_f.Base.Has(_target, debuff));
    }

    // 2回目でも追加効果は起きる: 追加効果を持つ技なら、要求に追加効果が入り、発動すると1回呼ばれる
    [Test]
    public void Execute_isFollowUpでも追加効果が要求に入る()
    {
        var ability = _f.Track(ScriptableObject.CreateInstance<FollowUpWithEffectAbilityDataAsset>());
        SetUpFollowUp(ability, attackCount: 1);
        _f.Give(_user, _gunner);

        var (_, request) = Run(ability, _user, _target, isFollowUp: true);
        Assert.IsNotNull(request.AdditionalEffect, "追加効果が要求に入っていない");
        request.AdditionalEffect.Invoke();

        Assert.AreEqual(1, ability.CalledCount);
    }

    // 2回目でもかばうは改めて決まる: 敵の単体の追撃がかばわれた味方を狙うと、ヒットの対象はかばうキャラにすり替わる
    [Test]
    public void Execute_isFollowUpでもかばうが起きる()
    {
        var enemy = _f.Enemies[0];
        var covered = _f.Players[0];
        var knight = _f.Players[1];
        var ability = CreateFollowUp(attackCount: 1);
        _f.Give(enemy, _gunner);
        _f.Give(covered, _f.CreateCoverBuff(), knight);

        var (_, request) = Run(ability, enemy, covered, isFollowUp: true);

        Assert.AreSame(knight, request.Hits[0].TargetDamages.Single().Target);
    }

    // 2回目でもクリティカルは改めて判定される: クリティカル率を上げる効果があれば乱数を引き、当たればクリティカルになる
    [Test]
    public void Execute_isFollowUpでもクリティカルが判定される()
    {
        var ability = CreateFollowUp(attackCount: 1);
        _f.Give(_user, _gunner);
        _f.Give(_user, _f.CreateCriticalRateBuff("会心（テスト用）", 0.4f, onlyWhenTargetHasNoBuffs: false));
        _f.Random.Enqueue(0);

        var (_, request) = Run(ability, _user, _target, isFollowUp: true);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _target).IsCritical);
    }

    // 2回目でも弱点は改めて判定される: 相手の弱点の属性なら、ヒットに弱点の印が付く
    [Test]
    public void Execute_isFollowUpでも弱点の印が付く()
    {
        var ability = CreateFollowUp(attackCount: 1);
        ability.Attribute = AttributeType.Fire;
        _f.Give(_user, _gunner);
        WeaknessTestHelper.SetResistance(_target, AttributeType.Fire, -0.5f);

        var (_, request) = Run(ability, _user, _target, isFollowUp: true);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _target).IsWeakness);
    }

    // ---- 部品 ----

    // アビリティを実行して、戻り値の予約と、AbilityMotionStateに渡った要求を返す。
    // isFollowUp を false にした呼び出しは、引数を省略した通常の実行と同じ扱い(設計書: 追撃として呼ばれたときだけ isFollowUp)
    (AbilityReservations Reservations, AbilityMotionRequest Request) Run(
        AbilityDataAsset ability, CharacterStatus user, CharacterStatus selectedTarget, bool isFollowUp = false, AbilityUseManager useManager = null)
    {
        _f.Base.AssertParticipants(user, selectedTarget);

        AbilityMotionRequest? received = null;
        using var subscription = _state.OnMotionRequested.Subscribe(r => received = r);
        var reservations = AbilityExecutor.Execute(
            ability, user, _f.Characters, _f.Manager, _f.Base.SpecialParameterManager, _f.Base.TurnOrderCalculator, _state,
            selectedTarget: selectedTarget, random: _f.Random, abilityUseManager: useManager, isFollowUp: isFollowUp);
        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        Assert.IsNotNull(reservations, "予約がnullで返った");
        return (reservations, received.Value);
    }

    // アクアバレット相当: 単体・威力20・ステート AquaBullet・RequiredBuff は _gunner
    FollowUpAbilityDataAsset CreateFollowUp(int attackCount = 3)
    {
        var ability = _f.Track(ScriptableObject.CreateInstance<FollowUpAbilityDataAsset>());
        SetUpFollowUp(ability, attackCount);
        return ability;
    }

    void SetUpFollowUp(FollowUpAbilityDataAsset ability, int attackCount)
    {
        ability.Name = "2-アクアバレット";
        ability.Power = CriticalBattleFixture.Power;
        ability.AttackCount = attackCount;
        ability.MotionStateName = "AquaBullet";
        ability.Target = AbilityTarget.Single;
        ability.AttackType = AttackType.Ranged;
        ability.Attribute = AttributeType.Water;
        ability.RequiredBuff = _gunner;
    }

    // バフの判定はIdで行われるため、Idを採番したバフを作る(OnValidateはCreateInstanceでは呼ばれない)
    BuffDataAsset CreateBuff(string name)
    {
        var buff = _f.Track(ScriptableObject.CreateInstance<BuffDataAsset>());
        buff.Name = name;
        buff.DurationTurns = 5;
        buff.Frame = EffectFrame.Silver;
        buff.Category = BuffCategory.Other;
        AbilityUseTestFixture.EnsureStatusEffectId(buff);
        return buff;
    }

    // 大地の魔力: 次の1回は使用回数を減らさず、1発ごとのダメージが multiplier 倍(既定は実際と同じ1.05倍)になる(持続2ターン)
    NextAbilityBuffDataAsset CreateEarthPower(float multiplier = 1.05f)
    {
        var buff = _f.Track(ScriptableObject.CreateInstance<NextAbilityBuffDataAsset>());
        buff.Name = "大地の魔力";
        buff.DurationTurns = 2;
        buff.Frame = EffectFrame.Silver;
        buff.DamageMultiplier = multiplier;
        buff.SkipUseCost = true;
        AbilityUseTestFixture.EnsureStatusEffectId(buff);
        return buff;
    }

    // 絶対の大魔導士(攻撃した相手に付いているトラップを誘発する)
    TrapTriggerBuffDataAsset CreateTrapTriggerBuff()
    {
        var buff = _f.Track(ScriptableObject.CreateInstance<TrapTriggerBuffDataAsset>());
        buff.Name = "絶対の大魔導士";
        buff.DurationTurns = 5;
        buff.Frame = EffectFrame.Gold;
        AbilityUseTestFixture.EnsureStatusEffectId(buff);
        return buff;
    }

    // 反撃の構えを owner に付ける(付けたキャラ=本人)
    void GiveCounterStance(CharacterStatus owner)
    {
        var stance = _counters.CreateCounterStance(_counters.CreateCounterAbility());
        _f.Give(owner, stance);
    }

    // 追加効果を持つ追撃の技(呼ばれた回数を数える)
    class FollowUpWithEffectAbilityDataAsset : FollowUpAbilityDataAsset
    {
        public int CalledCount;

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            CalledCount++;
        }
    }
}
