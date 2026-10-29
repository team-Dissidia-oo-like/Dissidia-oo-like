using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// EnemyAbilitySelector(敵の手番に使うアビリティと対象を決める)の選び方を、設計書(Spec-Documents システム/敵AI/README.md)の
// 仕様1〜4・対象選びに沿って検証する。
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

    // 成立した条件付きアビリティが複数あれば、その中(条件なし・不成立のものを含まない)から等確率で選ばれる
    [Test]
    public void Select_成立した条件付きが複数あればその中から等確率で選ぶ()
    {
        var unconditional = CreateAbility("条件なし", AbilityTarget.All);
        var satisfiedA = CreateAbility("成立A", AbilityTarget.All, usable: true, CreateCondition(true));
        var unsatisfied = CreateAbility("不成立", AbilityTarget.All, usable: true, CreateCondition(false));
        var satisfiedB = CreateAbility("成立B", AbilityTarget.All, usable: true, CreateCondition(true));
        var (actor, characters) = CreateParty(unconditional, satisfiedA, unsatisfied, satisfiedB);

        var selected = SelectAbilityForEveryIndex(actor, characters, candidateCount: 2);

        CollectionAssert.AreEquivalent(new[] { satisfiedA, satisfiedB }, selected);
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

    // ---- ヘルパー ----

    EnemyAbilitySelector Selector(Func<int, int> picker) => new EnemyAbilitySelector(new FakeRandomSource(picker));

    // 乱数が返す添字を0..candidateCount-1まで変えてSelectし、選ばれたアビリティを集める。
    // 候補数と異なるmaxExclusiveでの呼び出し(対象選びなど)には0を返す
    List<AbilityDataAsset> SelectAbilityForEveryIndex(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, int candidateCount)
    {
        var selected = new List<AbilityDataAsset>();
        for (var index = 0; index < candidateCount; index++)
        {
            var captured = index;
            var random = new FakeRandomSource(max => max == candidateCount ? captured : 0);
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

    // maxExclusiveごとに返す添字をテストから決められる乱数。呼び出し時のmaxExclusiveを記録する
    class FakeRandomSource : IRandomSource
    {
        readonly Func<int, int> _picker;

        public FakeRandomSource(Func<int, int> picker)
        {
            _picker = picker;
        }

        public List<int> RequestedMaxValues { get; } = new();

        public int Next(int maxExclusive)
        {
            RequestedMaxValues.Add(maxExclusive);
            return _picker(maxExclusive);
        }

        public double NextDouble() => throw new NotSupportedException();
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
