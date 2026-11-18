using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// EnemyAbilitySelector(敵の手番に使うアビリティと対象を決める)の選び方を、設計書(Spec-Documents システム/敵AI/README.md)の
// 仕様1〜4・対象選びに沿って検証する。
// 発動条件が成立したアビリティを確率(AbilityDataAsset.ActivationProbability)で選ぶ部分は、
// Notion チケット#408「実装方針」の「1. 発動条件が成立したアビリティを確率で使う」を根拠にする。
//
// 設計書に書かれていない細部は、以下を前提にしている(実装時にずれていたらテスト側を合わせてよい):
// - コンストラクタは new EnemyAbilitySelector(IRandomSource random)
// - Select(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, IAbilityContext context) が
//   EnemyAction(class)または null を返す。候補アビリティは actor.Abilities から取る
// - EnemyAction は Ability(AbilityDataAsset) と Target(CharacterStatus、全体対象なら null)を公開する
// - IRandomSource は int Next(int maxExclusive) を持ち、0以上maxExclusive未満の添字を返す
// - AbilityActivationConditionDataAsset は public abstract bool IsSatisfied(AbilityActivationContext context) を持つ
// - AbilityActivationContext は Actor / Ability / AliveOpponents / AbilityContext を公開する
// - AbilityDataAsset.ActivationConditions は AbilityActivationConditionDataAsset[]
//
// 「等確率」は、乱数が返しうる添字0..n-1をすべて試したときに、選ばれる結果が候補全体と1対1で対応することで検証する
// (候補の並び順には依存しない)。
public class EnemyAbilitySelector_Test
{
    readonly List<Object> _created = new();
    FakeAbilityContext _context;

    [SetUp]
    public void SetUp()
    {
        _context = new FakeAbilityContext();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // ---- 1. 使用可否 ----

    // 使えない(IsUsable=false)アビリティは、発動条件が成立していても選ばれず、条件なしのアビリティが選ばれる
    [Test]
    public void Select_使えないアビリティは発動条件が成立していても選ばれない()
    {
        var unusableConditional = CreateAbility("使えない条件付き", AbilityTarget.All, usable: false, CreateCondition(true));
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var (actor, characters) = CreateParty(unusableConditional, unconditional);

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(unconditional, result.Ability);
    }

    // 使えない条件なしアビリティは候補から外れ、残りの使える条件なしアビリティだけから等確率で選ばれる
    [Test]
    public void Select_使えない条件なしアビリティは等確率の候補から外れる()
    {
        var usableA = CreateAbility("A", AbilityTarget.All);
        var unusable = CreateAbility("使えない", AbilityTarget.All, usable: false);
        var usableB = CreateAbility("B", AbilityTarget.All);
        var (actor, characters) = CreateParty(usableA, unusable, usableB);

        var selected = SelectAbilityForEveryIndex(actor, characters, candidateCount: 2);

        CollectionAssert.AreEquivalent(new[] { usableA, usableB }, selected);
    }

    // 使えないアビリティしか持たない場合は何もしない(null)
    [Test]
    public void Select_使えるアビリティが無ければnullを返す()
    {
        var unusable = CreateAbility("使えない", AbilityTarget.All, usable: false);
        var (actor, characters) = CreateParty(unusable);

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNull(result);
    }

    // 使えないアビリティの発動条件は判定されない(使用可否が先、発動条件が後)
    [Test]
    public void Select_使えないアビリティの発動条件は判定しない()
    {
        var condition = CreateCondition(true);
        var unusableConditional = CreateAbility("使えない条件付き", AbilityTarget.All, usable: false, condition);
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var (actor, characters) = CreateParty(unusableConditional, unconditional);

        Selector(_ => 0).Select(actor, characters, _context);

        Assert.AreEqual(0, condition.CallCount);
    }

    // ---- 2. 成立した条件付きを優先 ----

    // 発動条件が成立した条件付きアビリティがあれば、条件なしアビリティより優先して選ばれる
    [Test]
    public void Select_成立した条件付きアビリティを条件なしより優先する()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfied = CreateAbility("成立", AbilityTarget.All, usable: true, CreateCondition(true));
        var (actor, characters) = CreateParty(unconditional, satisfied);

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(satisfied, result.Ability);
    }

    // ---- 3. 条件なしから等確率 ----

    // 成立した条件付きが無ければ、条件なしアビリティ(不成立の条件付きを含まない)から等確率で選ばれる
    [Test]
    public void Select_成立した条件付きが無ければ条件なしから等確率で選ぶ()
    {
        var unconditionalA = CreateAbility("条件なしA", AbilityTarget.All);
        var unsatisfied = CreateAbility("不成立", AbilityTarget.All, usable: true, CreateCondition(false));
        var unconditionalB = CreateAbility("条件なしB", AbilityTarget.All);
        var unconditionalC = CreateAbility("条件なしC", AbilityTarget.All);
        var (actor, characters) = CreateParty(unconditionalA, unsatisfied, unconditionalB, unconditionalC);

        var selected = SelectAbilityForEveryIndex(actor, characters, candidateCount: 3);

        CollectionAssert.AreEquivalent(new[] { unconditionalA, unconditionalB, unconditionalC }, selected);
    }

    // ActivationConditionsが空配列のアビリティは「条件なし」として扱われる
    [Test]
    public void Select_ActivationConditionsが空配列なら条件なしとして選ばれる()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        unconditional.ActivationConditions = Array.Empty<AbilityActivationConditionDataAsset>();
        var (actor, characters) = CreateParty(unconditional);

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(unconditional, result.Ability);
    }

    // ---- 4. 何もしない ----

    // 発動条件が不成立の条件付きアビリティしか無ければ、条件なしの候補にも入らないため何もしない(null)
    [Test]
    public void Select_不成立の条件付きしか無ければnullを返す()
    {
        var unsatisfied = CreateAbility("不成立", AbilityTarget.All, usable: true, CreateCondition(false));
        var (actor, characters) = CreateParty(unsatisfied);

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNull(result);
    }

    // アビリティを1つも持たない敵は何もしない(null)
    [Test]
    public void Select_アビリティを持たなければnullを返す()
    {
        var (actor, characters) = CreateParty();

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNull(result);
    }

    // ---- 複数の発動条件(AND) ----

    // 発動条件が複数付いたアビリティは、すべて成立したときだけ選ばれる(1つでも不成立なら条件なしが選ばれる)
    [TestCase(true, true, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, false)]
    public void Select_複数の発動条件はすべて成立したときだけ選ばれる(bool first, bool second, bool expectConditionalSelected)
    {
        var conditional = CreateAbility("2条件", AbilityTarget.All, usable: true, CreateCondition(first), CreateCondition(second));
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var (actor, characters) = CreateParty(conditional, unconditional);

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(expectConditionalSelected ? conditional : unconditional, result.Ability);
    }

    // ---- 発動条件に渡す判定材料 ----

    // 発動条件には、行動者・判定中のアビリティ・Selectに渡したIAbilityContextが渡される
    [Test]
    public void Select_発動条件に行動者と判定中のアビリティとIAbilityContextが渡される()
    {
        var condition = CreateCondition(true);
        var conditional = CreateAbility("条件付き", AbilityTarget.All, usable: true, condition);
        var (actor, characters) = CreateParty(conditional);

        Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(condition.LastContext, "発動条件が判定されていない");
        Assert.AreSame(actor, condition.LastContext.Actor);
        Assert.AreSame(conditional, condition.LastContext.Ability);
        Assert.AreSame(_context, condition.LastContext.AbilityContext);
    }

    // 発動条件に渡す相手の一覧は、生きている相手(行動者と別陣営)だけで、戦闘不能の相手と味方は含まない
    [Test]
    public void Select_発動条件に渡す相手の一覧は生きている相手だけ()
    {
        var condition = CreateCondition(true);
        var conditional = CreateAbility("条件付き", AbilityTarget.All, usable: true, condition);
        var (actor, characters) = CreateParty(new[] { conditional }, playerCount: 3, extraEnemyCount: 1);
        var players = characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        players[1].SetCurrentHp(0);

        Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(condition.LastContext, "発動条件が判定されていない");
        CollectionAssert.AreEquivalent(new[] { players[0], players[2] }, condition.LastContext.AliveOpponents);
    }

    // 条件付きアビリティが複数ある場合、各発動条件にはそれぞれ自分が付いているアビリティが渡される
    [Test]
    public void Select_各発動条件には自分が付いているアビリティが渡される()
    {
        var conditionA = CreateCondition(false);
        var conditionB = CreateCondition(false);
        var abilityA = CreateAbility("A", AbilityTarget.All, usable: true, conditionA);
        var abilityB = CreateAbility("B", AbilityTarget.All, usable: true, conditionB);
        var (actor, characters) = CreateParty(abilityA, abilityB);

        Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(conditionA.LastContext, "発動条件Aが判定されていない");
        Assert.IsNotNull(conditionB.LastContext, "発動条件Bが判定されていない");
        Assert.AreSame(abilityA, conditionA.LastContext.Ability);
        Assert.AreSame(abilityB, conditionB.LastContext.Ability);
    }

    // ---- 対象選び ----

    // 単体攻撃(Single)の対象は、生きている相手から等確率で選ばれる(戦闘不能の相手・味方は選ばれない)
    [Test]
    public void Select_単体攻撃の対象は生きている相手から等確率で選ぶ()
    {
        var single = CreateAbility("単体", AbilityTarget.Single);
        var (actor, characters) = CreateParty(new[] { single }, playerCount: 4, extraEnemyCount: 1);
        var players = characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        players[2].SetCurrentHp(0);
        var alivePlayers = new[] { players[0], players[1], players[3] };

        var targets = SelectTargetForEveryIndex(actor, characters, candidateCount: alivePlayers.Length);

        CollectionAssert.AreEquivalent(alivePlayers, targets);
    }

    // 単体攻撃で生きている相手が1人だけなら、その相手が対象になる
    [Test]
    public void Select_単体攻撃で生きている相手が1人ならその相手が対象になる()
    {
        var single = CreateAbility("単体", AbilityTarget.Single);
        var (actor, characters) = CreateParty(new[] { single }, playerCount: 2, extraEnemyCount: 0);
        var players = characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        players[0].SetCurrentHp(0);

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(players[1], result.Target);
    }

    // 味方単体(SingleAlly)の対象は、生きている味方(自分を含む)から等確率で選ばれる(戦闘不能の味方・相手は選ばれない)
    [Test]
    public void Select_味方単体の対象は自分を含む生きている味方から等確率で選ぶ()
    {
        var singleAlly = CreateAbility("味方単体", AbilityTarget.SingleAlly);
        var (actor, characters) = CreateParty(new[] { singleAlly }, playerCount: 2, extraEnemyCount: 3);
        var otherEnemies = characters.Where(c => c.Team == CharacterTeam.Enemy && c != actor).ToList();
        otherEnemies[1].SetCurrentHp(0);
        var aliveAllies = new[] { actor, otherEnemies[0], otherEnemies[2] };

        var targets = SelectTargetForEveryIndex(actor, characters, candidateCount: aliveAllies.Length);

        CollectionAssert.AreEquivalent(aliveAllies, targets);
    }

    // 全体対象(相手全体・味方全体)のアビリティは対象を選ばず、EnemyAction.Targetはnullになる
    [TestCase(AbilityTarget.All)]
    [TestCase(AbilityTarget.AllAlly)]
    public void Select_全体対象のアビリティは対象がnullになる(AbilityTarget target)
    {
        var ability = CreateAbility("全体", target);
        var (actor, characters) = CreateParty(new[] { ability }, playerCount: 2, extraEnemyCount: 1);

        var result = Selector(_ => 0).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(ability, result.Ability);
        Assert.IsNull(result.Target);
    }

    // ランダム対象(RandomOpponent)のアビリティは敵AIが対象を選ばず、EnemyAction.Targetはnullになる(1発ごとの対象はAbilityExecutorが選ぶ。D-201)。
    // 対象を選ぶための乱数も引かない(アビリティ選びの候補が1件のときの乱数だけ)
    [Test]
    public void Select_ランダム対象のアビリティは対象がnullになる()
    {
        var ability = CreateAbility("あばれる", AbilityTarget.RandomOpponent);
        var (actor, characters) = CreateParty(new[] { ability }, playerCount: 3, extraEnemyCount: 1);
        var random = new FakeRandomSource(_ => 0);

        var result = new EnemyAbilitySelector(random).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(ability, result.Ability);
        Assert.IsNull(result.Target);
        CollectionAssert.DoesNotContain(random.RequestedMaxValues, 3, "生きている相手の人数ぶんの乱数(対象選び)を引いてはいけない");
    }

    // ---- 確率での選択(チケット#408 実装方針1): 成立組と条件なし組の両方がある ----
    // 成立組があるときはNextDouble()を1回引き、成立組をactor.Abilitiesの並び順に累積したActivationProbabilityと比べ、
    // 「引いた値 < 累積値」となった最初のアビリティを選ぶ。どれにも当たらなければ条件なし組からNext(件数)で等確率に選ぶ

    // 引いた値が成立したアビリティのActivationProbabilityより小さければ、そのアビリティが選ばれる
    [Test]
    public void Select_引いた値が確率より小さければ成立したアビリティを選ぶ()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfied = CreateSatisfied("成立", 0.5f);
        var (actor, characters) = CreateParty(unconditional, satisfied);

        var result = Selector(_ => 0, nextDouble: 0.49).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(satisfied, result.Ability);
    }

    // 引いた値がActivationProbabilityとちょうど等しいときは当たらず(引いた値 < 累積値 ではない)、条件なしが選ばれる
    [Test]
    public void Select_引いた値が確率と等しければ条件なしを選ぶ()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfied = CreateSatisfied("成立", 0.5f);
        var (actor, characters) = CreateParty(unconditional, satisfied);

        var result = Selector(_ => 0, nextDouble: 0.5).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(unconditional, result.Ability);
    }

    // 成立組に当たらなかったときは、条件なし組(不成立の条件付き・成立組を含まない)から等確率で選ばれる
    [Test]
    public void Select_成立組に当たらなければ条件なし組から等確率で選ぶ()
    {
        var unconditionalA = CreateAbility("条件なしA", AbilityTarget.All);
        var satisfied = CreateSatisfied("成立", 0.5f);
        var unsatisfied = CreateAbility("不成立", AbilityTarget.All, usable: true, CreateCondition(false));
        var unconditionalB = CreateAbility("条件なしB", AbilityTarget.All);
        var (actor, characters) = CreateParty(unconditionalA, satisfied, unsatisfied, unconditionalB);

        var selected = SelectAbilityForEveryIndex(actor, characters, candidateCount: 2, nextDouble: 0.9);

        CollectionAssert.AreEquivalent(new[] { unconditionalA, unconditionalB }, selected);
    }

    // チケットの例(ほのお0.5・オイル0.4が成立、条件なしがかじる・超音波)で、引いた値に応じて
    // ほのお[0, 0.5)・オイル[0.5, 0.9)・条件なし[0.9, 1) に振り分けられる
    [TestCase(0.0, "ほのお")]
    [TestCase(0.49, "ほのお")]
    [TestCase(0.5, "オイル")]
    [TestCase(0.89, "オイル")]
    [TestCase(0.95, "かじる")]
    public void Select_成立組は並び順に確率を累積して選ばれる(double nextDouble, string expectedName)
    {
        var bite = CreateAbility("かじる", AbilityTarget.All);
        var fire = CreateSatisfied("ほのお", 0.5f);
        var ultrasound = CreateAbility("超音波", AbilityTarget.All);
        var oil = CreateSatisfied("オイル", 0.4f);
        var (actor, characters) = CreateParty(bite, fire, ultrasound, oil);

        // 条件なし組に落ちたときは先頭(かじる)を選ばせる
        var result = Selector(_ => 0, nextDouble).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedName, result.Ability.Name);
    }

    // 累積はactor.Abilitiesの並び順で行う(確率の大小順ではない)。0.6→0.2の並びで0.7を引くと、後ろの0.2のアビリティが選ばれる
    [Test]
    public void Select_累積はactorのアビリティの並び順で行う()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var high = CreateSatisfied("高確率", 0.6f);
        var low = CreateSatisfied("低確率", 0.2f);
        var (actor, characters) = CreateParty(unconditional, high, low);

        var result = Selector(_ => 0, nextDouble: 0.7).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(low, result.Ability);
    }

    // 発動条件が不成立の条件付きアビリティの確率は累積に含めない(先頭の不成立0.5を数えると0.2で不成立側に当たってしまう)
    [TestCase(0.2, "成立")]
    [TestCase(0.4, "条件なし")]
    public void Select_不成立の条件付きの確率は累積に含めない(double nextDouble, string expectedName)
    {
        var unsatisfied = CreateAbility("不成立", AbilityTarget.All, usable: true, CreateCondition(false));
        unsatisfied.ActivationProbability = 0.5f;
        var satisfied = CreateSatisfied("成立", 0.3f);
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var (actor, characters) = CreateParty(unsatisfied, satisfied, unconditional);

        var result = Selector(_ => 0, nextDouble).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedName, result.Ability.Name);
    }

    // 使えない(IsUsable=false)条件付きアビリティの確率も累積に含めない
    [Test]
    public void Select_使えない条件付きの確率は累積に含めない()
    {
        var unusable = CreateAbility("使えない", AbilityTarget.All, usable: false, CreateCondition(true));
        unusable.ActivationProbability = 0.5f;
        var satisfied = CreateSatisfied("成立", 0.3f);
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var (actor, characters) = CreateParty(unusable, satisfied, unconditional);

        var result = Selector(_ => 0, nextDouble: 0.2).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(satisfied, result.Ability);
    }

    // ActivationProbabilityが0の成立したアビリティは、引いた値が0でも選ばれず、条件なしが選ばれる
    [Test]
    public void Select_確率0の成立したアビリティは選ばれない()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfied = CreateSatisfied("成立", 0f);
        var (actor, characters) = CreateParty(unconditional, satisfied);

        var result = Selector(_ => 0, nextDouble: 0.0).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(unconditional, result.Ability);
    }

    // ActivationProbabilityが1の成立したアビリティは、引いた値が1未満の最大近くでも選ばれる
    [Test]
    public void Select_確率1の成立したアビリティは必ず選ばれる()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfied = CreateSatisfied("成立", 1f);
        var (actor, characters) = CreateParty(unconditional, satisfied);

        var result = Selector(_ => 0, nextDouble: 0.999999).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(satisfied, result.Ability);
    }

    // ---- 確率での選択: 成立組の確率の合計が1を超える場合の縮小 ----

    // 成立組の確率の合計が1を超える(0.6と0.6)と比率を保って合計1(0.5と0.5)に縮められ、条件なしは選ばれない
    [TestCase(0.0, "成立A")]
    [TestCase(0.45, "成立A")]
    [TestCase(0.55, "成立B")]
    [TestCase(0.999999, "成立B")]
    public void Select_成立組の確率の合計が1を超えたら比率を保って合計1に縮める(double nextDouble, string expectedName)
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfiedA = CreateSatisfied("成立A", 0.6f);
        var satisfiedB = CreateSatisfied("成立B", 0.6f);
        var (actor, characters) = CreateParty(unconditional, satisfiedA, satisfiedB);

        var result = Selector(_ => 0, nextDouble).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedName, result.Ability.Name);
    }

    // 縮小は比率を保つ(0.9と0.3 → 0.75と0.25)。0.7なら前、0.8なら後ろが選ばれる
    [TestCase(0.7, "成立A")]
    [TestCase(0.8, "成立B")]
    public void Select_縮小は確率の比率を保つ(double nextDouble, string expectedName)
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfiedA = CreateSatisfied("成立A", 0.9f);
        var satisfiedB = CreateSatisfied("成立B", 0.3f);
        var (actor, characters) = CreateParty(unconditional, satisfiedA, satisfiedB);

        var result = Selector(_ => 0, nextDouble).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedName, result.Ability.Name);
    }

    // 合計がちょうど1(0.5と0.5)なら、引いた値が1未満の最大近くでも成立組が選ばれ、条件なしは選ばれない
    [Test]
    public void Select_成立組の確率の合計がちょうど1なら条件なしは選ばれない()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfiedA = CreateSatisfied("成立A", 0.5f);
        var satisfiedB = CreateSatisfied("成立B", 0.5f);
        var (actor, characters) = CreateParty(unconditional, satisfiedA, satisfiedB);

        var result = Selector(_ => 0, nextDouble: 0.999999).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(satisfiedB, result.Ability);
    }

    // 合計が1未満(0.2と0.3)なら縮小・拡大はされず、残り(0.5以上)は条件なしに回る
    [Test]
    public void Select_成立組の確率の合計が1未満なら拡大せず残りは条件なしに回る()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfiedA = CreateSatisfied("成立A", 0.2f);
        var satisfiedB = CreateSatisfied("成立B", 0.3f);
        var (actor, characters) = CreateParty(unconditional, satisfiedA, satisfiedB);

        var result = Selector(_ => 0, nextDouble: 0.6).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(unconditional, result.Ability);
    }

    // ---- 確率での選択: 条件なし組が空の場合 ----

    // 条件なし組が空なら、成立組からActivationProbabilityの比率どおりに選ぶ(0.2と0.6 → 0.25と0.75)
    [TestCase(0.0, "成立A")]
    [TestCase(0.22, "成立A")]
    [TestCase(0.3, "成立B")]
    public void Select_条件なし組が空なら成立組から確率の比率どおりに選ぶ(double nextDouble, string expectedName)
    {
        var satisfiedA = CreateSatisfied("成立A", 0.2f);
        var satisfiedB = CreateSatisfied("成立B", 0.6f);
        var (actor, characters) = CreateParty(satisfiedA, satisfiedB);

        var result = Selector(_ => 0, nextDouble).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedName, result.Ability.Name);
    }

    // 条件なし組が空なら、確率の合計が1未満(0.2と0.6)でも、引いた値が合計以上(0.9)のときに何もしないことはなく必ずどれかを使う
    [Test]
    public void Select_条件なし組が空なら確率の合計が1未満でも必ずどれかを使う()
    {
        var satisfiedA = CreateSatisfied("成立A", 0.2f);
        var satisfiedB = CreateSatisfied("成立B", 0.6f);
        var (actor, characters) = CreateParty(satisfiedA, satisfiedB);

        var result = Selector(_ => 0, nextDouble: 0.9).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(satisfiedB, result.Ability);
    }

    // 条件なし組が空で成立したアビリティが1つだけなら、確率が1未満(0.1)で大きな値を引いても、それが選ばれる
    [Test]
    public void Select_条件なし組が空で成立が1つならその確率によらず選ばれる()
    {
        var satisfied = CreateSatisfied("成立", 0.1f);
        var (actor, characters) = CreateParty(satisfied);

        var result = Selector(_ => 0, nextDouble: 0.999999).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(satisfied, result.Ability);
    }

    // 条件なし組が空なら、確率の合計が1を超えて(0.8と0.8)いても比率どおり(0.5と0.5)に選ぶ
    [TestCase(0.4, "成立A")]
    [TestCase(0.6, "成立B")]
    public void Select_条件なし組が空で確率の合計が1を超えても比率どおりに選ぶ(double nextDouble, string expectedName)
    {
        var satisfiedA = CreateSatisfied("成立A", 0.8f);
        var satisfiedB = CreateSatisfied("成立B", 0.8f);
        var (actor, characters) = CreateParty(satisfiedA, satisfiedB);

        var result = Selector(_ => 0, nextDouble).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedName, result.Ability.Name);
    }

    // 条件なし組が空なら、確率0の成立したアビリティは(比率0なので)選ばれず、確率が0より大きい方が選ばれる
    [Test]
    public void Select_条件なし組が空なら確率0の成立したアビリティは選ばれない()
    {
        var zero = CreateSatisfied("確率0", 0f);
        var positive = CreateSatisfied("確率あり", 0.5f);
        var (actor, characters) = CreateParty(zero, positive);

        var result = Selector(_ => 0, nextDouble: 0.0).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(positive, result.Ability);
    }

    // 条件なし組が空で確率の合計が0なら、成立組から等確率で選ぶ。
    // 等確率の引き方(NextDoubleかNext(件数)か)は方針に書かれていないため、どちらで実装されていても
    // 各候補の区間・添字を1つずつ試したときに、選ばれる結果が成立組全体と1対1で対応することで検証する
    [Test]
    public void Select_条件なし組が空で確率の合計が0なら成立組から等確率で選ぶ()
    {
        var satisfiedA = CreateSatisfied("成立A", 0f);
        var unsatisfied = CreateAbility("不成立", AbilityTarget.All, usable: true, CreateCondition(false));
        var satisfiedB = CreateSatisfied("成立B", 0f);
        var satisfiedC = CreateSatisfied("成立C", 0f);
        var (actor, characters) = CreateParty(satisfiedA, unsatisfied, satisfiedB, satisfiedC);
        const int candidateCount = 3;

        var selected = new List<AbilityDataAsset>();
        for (var index = 0; index < candidateCount; index++)
        {
            var captured = index;
            var random = new FakeRandomSource(max => max == candidateCount ? captured : 0, (index + 0.5) / candidateCount);
            var result = new EnemyAbilitySelector(random).Select(actor, characters, _context);
            Assert.IsNotNull(result, $"{index}番目の区間・添字でnullが返った");
            selected.Add(result.Ability);
        }

        CollectionAssert.AreEquivalent(new[] { satisfiedA, satisfiedB, satisfiedC }, selected);
    }

    // 条件なし組が空で、成立したアビリティが確率0の1つだけでも、何もしないことはなくそれが選ばれる
    [Test]
    public void Select_条件なし組が空で確率0の成立が1つだけでもそれが選ばれる()
    {
        var satisfied = CreateSatisfied("成立", 0f);
        var (actor, characters) = CreateParty(satisfied);

        var result = Selector(_ => 0, nextDouble: 0.5).Select(actor, characters, _context);

        Assert.IsNotNull(result);
        Assert.AreSame(satisfied, result.Ability);
    }

    // ---- 確率での選択: 乱数の使い方・既定値・対象選び ----

    // 成立組と条件なし組の両方があり成立組に当たったとき、NextDoubleは1回だけ引かれ、条件なし組の件数でNextは引かれない
    [Test]
    public void Select_成立組に当たったときNextDoubleを1回だけ引き条件なし組の乱数は引かない()
    {
        var unconditionalA = CreateAbility("条件なしA", AbilityTarget.All);
        var unconditionalB = CreateAbility("条件なしB", AbilityTarget.All);
        var satisfied = CreateSatisfied("成立", 0.5f);
        var (actor, characters) = CreateParty(unconditionalA, unconditionalB, satisfied);
        var random = new FakeRandomSource(_ => 0, nextDouble: 0.1);

        new EnemyAbilitySelector(random).Select(actor, characters, _context);

        Assert.AreEqual(1, random.NextDoubleCallCount);
        CollectionAssert.DoesNotContain(random.RequestedMaxValues, 2, "成立組に当たったのに条件なし組の件数で乱数を引いてはいけない");
    }

    // 成立組に当たらなかったとき、NextDoubleは1回だけ引かれ、その後に条件なし組の件数でNextが引かれる
    [Test]
    public void Select_成立組に当たらなかったときNextDoubleを1回引いた後に条件なし組の件数でNextを引く()
    {
        var unconditionalA = CreateAbility("条件なしA", AbilityTarget.All);
        var unconditionalB = CreateAbility("条件なしB", AbilityTarget.All);
        var satisfied = CreateSatisfied("成立", 0.5f);
        var (actor, characters) = CreateParty(unconditionalA, unconditionalB, satisfied);
        var random = new FakeRandomSource(_ => 0, nextDouble: 0.9);

        new EnemyAbilitySelector(random).Select(actor, characters, _context);

        Assert.AreEqual(1, random.NextDoubleCallCount);
        Assert.Contains(2, random.RequestedMaxValues, "条件なし組の件数で乱数が引かれていない");
    }

    // 成立組が空のとき(条件なし組からの等確率選択)は、NextDoubleを引かない(今と同じ選び方)
    [Test]
    public void Select_成立組が空ならNextDoubleを引かない()
    {
        var unconditionalA = CreateAbility("条件なしA", AbilityTarget.All);
        var unsatisfied = CreateAbility("不成立", AbilityTarget.All, usable: true, CreateCondition(false));
        var unconditionalB = CreateAbility("条件なしB", AbilityTarget.All);
        var (actor, characters) = CreateParty(unconditionalA, unsatisfied, unconditionalB);
        var random = new FakeRandomSource(_ => 0);

        new EnemyAbilitySelector(random).Select(actor, characters, _context);

        Assert.AreEqual(0, random.NextDoubleCallCount);
    }

    // ActivationProbabilityの既定値は0.5
    [Test]
    public void ActivationProbability_既定値は0_5()
    {
        var ability = CreateAbility("既定値", AbilityTarget.All);

        Assert.AreEqual(0.5f, ability.ActivationProbability);
    }

    // 確率で選ばれた成立したアビリティが単体攻撃なら、対象は今と同じく生きている相手から等確率で選ばれる
    [Test]
    public void Select_確率で選ばれた単体攻撃の対象は生きている相手から等確率で選ぶ()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfiedSingle = CreateSatisfied("成立単体", 0.5f, AbilityTarget.Single);
        var (actor, characters) = CreateParty(new AbilityDataAsset[] { unconditional, satisfiedSingle }, playerCount: 4, extraEnemyCount: 1);
        var players = characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        players[2].SetCurrentHp(0);
        var alivePlayers = new[] { players[0], players[1], players[3] };

        var targets = new List<CharacterStatus>();
        for (var index = 0; index < alivePlayers.Length; index++)
        {
            var captured = index;
            var random = new FakeRandomSource(max => max == alivePlayers.Length ? captured : 0, nextDouble: 0.1);
            var result = new EnemyAbilitySelector(random).Select(actor, characters, _context);
            Assert.IsNotNull(result, $"添字{index}でnullが返った");
            Assert.AreSame(satisfiedSingle, result.Ability, "事前条件として成立した単体攻撃が選ばれていること");
            targets.Add(result.Target);
        }

        CollectionAssert.AreEquivalent(alivePlayers, targets);
    }

    // ---- ヘルパー ----

    EnemyAbilitySelector Selector(Func<int, int> picker, double nextDouble = 0.0) =>
        new EnemyAbilitySelector(new FakeRandomSource(picker, nextDouble));

    // 発動条件が成立する(結果trueの発動条件を1つ持つ)アビリティを、指定したActivationProbabilityで作る
    StubAbility CreateSatisfied(string name, float probability, AbilityTarget target = AbilityTarget.All)
    {
        var ability = CreateAbility(name, target, usable: true, CreateCondition(true));
        ability.ActivationProbability = probability;
        return ability;
    }

    // 乱数が返す添字を0..candidateCount-1まで変えてSelectし、選ばれたアビリティを集める。
    // 候補数と異なるmaxExclusiveでの呼び出し(対象選びなど)には0を返す
    // NextDoubleはnextDoubleを返す
    List<AbilityDataAsset> SelectAbilityForEveryIndex(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, int candidateCount, double nextDouble = 0.0)
    {
        var selected = new List<AbilityDataAsset>();
        for (var index = 0; index < candidateCount; index++)
        {
            var captured = index;
            var random = new FakeRandomSource(max => max == candidateCount ? captured : 0, nextDouble);
            var result = new EnemyAbilitySelector(random).Select(actor, characters, _context);
            Assert.IsNotNull(result, $"添字{index}でnullが返った");
            Assert.Contains(candidateCount, random.RequestedMaxValues, "候補数ぶんの範囲で乱数が引かれていない(等確率になっていない)");
            selected.Add(result.Ability);
        }
        return selected;
    }

    // 乱数が返す添字を0..candidateCount-1まで変えてSelectし、選ばれた対象を集める。
    // アビリティは1つだけ持たせる前提なので、アビリティ選び(候補1件)には0を返す
    List<CharacterStatus> SelectTargetForEveryIndex(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, int candidateCount)
    {
        Assert.Greater(candidateCount, 1, "アビリティ選びと区別するため、対象候補は2人以上で使う");
        var targets = new List<CharacterStatus>();
        for (var index = 0; index < candidateCount; index++)
        {
            var captured = index;
            var random = new FakeRandomSource(max => max == candidateCount ? captured : 0);
            var result = new EnemyAbilitySelector(random).Select(actor, characters, _context);
            Assert.IsNotNull(result, $"添字{index}でnullが返った");
            Assert.Contains(candidateCount, random.RequestedMaxValues, "対象候補数ぶんの範囲で乱数が引かれていない(等確率になっていない)");
            targets.Add(result.Target);
        }
        return targets;
    }

    // 行動者(敵)1体にabilitiesを持たせ、プレイヤーplayerCount人と、行動者以外の敵extraEnemyCount体を用意する。
    // charactersの先頭は行動者
    (CharacterStatus actor, IReadOnlyList<CharacterStatus> characters) CreateParty(params AbilityDataAsset[] abilities) =>
        CreateParty(abilities, playerCount: 2, extraEnemyCount: 0);

    (CharacterStatus actor, IReadOnlyList<CharacterStatus> characters) CreateParty(AbilityDataAsset[] abilities, int playerCount, int extraEnemyCount)
    {
        var actor = new CharacterStatus("enemy-actor", "行動者", null, CharacterTeam.Enemy, 10f, 0f, 0f, 100)
        {
            Abilities = abilities.ToList(),
        };
        var characters = new List<CharacterStatus> { actor };
        for (var i = 0; i < playerCount; i++)
        {
            characters.Add(new CharacterStatus($"player-{i}", $"プレイヤー{i}", null, CharacterTeam.Player, 10f, 0f, 0f, 100));
        }
        for (var i = 0; i < extraEnemyCount; i++)
        {
            characters.Add(new CharacterStatus($"enemy-{i}", $"敵{i}", null, CharacterTeam.Enemy, 10f, 0f, 0f, 100));
        }
        return (actor, characters);
    }

    StubAbility CreateAbility(string name, AbilityTarget target, bool usable = true, params AbilityActivationConditionDataAsset[] conditions)
    {
        var ability = ScriptableObject.CreateInstance<StubAbility>();
        ability.name = name;
        ability.Name = name;
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = target;
        ability.Usable = usable;
        ability.ActivationConditions = conditions;
        _created.Add(ability);
        return ability;
    }

    StubCondition CreateCondition(bool result)
    {
        var condition = ScriptableObject.CreateInstance<StubCondition>();
        condition.Result = result;
        _created.Add(condition);
        return condition;
    }

    // 使用可否をテストから直接切り替えられるアビリティ
    class StubAbility : AbilityDataAsset
    {
        public bool Usable = true;
        public override bool IsUsable(IAbilityContext context) => Usable;
    }

    // 判定結果を固定し、受け取った判定材料と呼び出し回数を記録する発動条件
    class StubCondition : AbilityActivationConditionDataAsset
    {
        public bool Result;
        public int CallCount { get; private set; }
        public AbilityActivationContext LastContext { get; private set; }

        public override bool IsSatisfied(AbilityActivationContext context)
        {
            CallCount++;
            LastContext = context;
            return Result;
        }
    }

    // maxExclusiveごとに返す添字と、NextDoubleが返す値をテストから決められる乱数。
    // 呼び出し時のmaxExclusiveとNextDoubleの呼び出し回数を記録する
    class FakeRandomSource : IRandomSource
    {
        readonly Func<int, int> _picker;
        readonly double _nextDouble;

        public FakeRandomSource(Func<int, int> picker, double nextDouble = 0.0)
        {
            _picker = picker;
            _nextDouble = nextDouble;
        }

        public List<int> RequestedMaxValues { get; } = new();
        public int NextDoubleCallCount { get; private set; }

        public int Next(int maxExclusive)
        {
            RequestedMaxValues.Add(maxExclusive);
            return _picker(maxExclusive);
        }

        public double NextDouble()
        {
            NextDoubleCallCount++;
            return _nextDouble;
        }
    }

    class FakeBuffState : ICharacterBuffState
    {
        public bool HasBuff(string buffId) => false;
        public bool HasDebuff(string debuffId) => false;
        public int BuffCount => 0;
        public int DebuffCount => 0;
        public int CountBuffsByCategory(BuffCategory category) => 0;
        public int CountDebuffsByCategory(DebuffCategory category) => 0;
    }

    class FakeAbilityContext : IAbilityContext
    {
        public ICharacterBuffState Self { get; } = new FakeBuffState();
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();
        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 100;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
