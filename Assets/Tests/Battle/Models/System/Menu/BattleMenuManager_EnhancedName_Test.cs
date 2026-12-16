using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// BattleMenuManager.StartSelectionが各選択肢に変化後の表示名(EnhancedName)を設定することを検証する(ticket-265)。
// 仕様: 使用可否と同じタイミング(一覧を出した時点、1回だけ)でability.ResolveEnhancedName(context)を渡す。
// contextがnullなら変化なし。使えないアビリティでも変化していればEnhancedNameを持つ。確定の挙動は変えない。
[TestFixture]
public class BattleMenuManager_EnhancedName_Test
{
    List<Object> _created;
    BattleMenuManager _battleMenuManager;
    BuffDataAsset _seiryu;
    BuffDataAsset _nureba;

    [SetUp]
    public void Setup()
    {
        _created = new List<Object>();
        _battleMenuManager = new BattleMenuManager();
        _seiryu = CreateBuff("青龍の加護");
        _nureba = CreateBuff("濡烏の加護");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // 変化しているアビリティ(ResolveEnhancedNameが名前を返す)の選択肢は、その名前をEnhancedNameに持つ
    [Test]
    public void StartSelection_変化しているアビリティの選択肢はEnhancedNameを持つ()
    {
        var actor = CreateActor(CreateFixedEnhancedAbility("疾風斬り+"));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.AreEqual("疾風斬り+", _battleMenuManager.AbilitySelectElements.CurrentValue[0].EnhancedName);
    }

    // 変化しているアビリティの選択肢は、IsEnhancedがtrueになる
    [Test]
    public void StartSelection_変化しているアビリティの選択肢はIsEnhancedがtrueになる()
    {
        var actor = CreateActor(CreateFixedEnhancedAbility("疾風斬り+"));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.IsTrue(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsEnhanced);
    }

    // 変化の仕組みを持たない土台のアビリティの選択肢は、EnhancedNameがnullでIsEnhancedがfalseになる
    [Test]
    public void StartSelection_土台のアビリティの選択肢は変化なしになる()
    {
        var actor = CreateActor(CreatePlainAbility());

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        var element = _battleMenuManager.AbilitySelectElements.CurrentValue[0];
        Assert.IsNull(element.EnhancedName);
        Assert.IsFalse(element.IsEnhanced);
    }

    // ResolveEnhancedNameが空文字を返すアビリティの選択肢は、IsEnhancedがfalseになる
    [Test]
    public void StartSelection_ResolveEnhancedNameが空文字なら選択肢は変化なしになる()
    {
        var actor = CreateActor(CreateFixedEnhancedAbility(""));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsEnhanced);
    }

    // ResolveEnhancedNameには、StartSelectionに渡したcontextがそのまま渡される
    [Test]
    public void StartSelection_ResolveEnhancedNameに渡したcontextが渡される()
    {
        var ability = CreateFixedEnhancedAbility("疾風斬り+");
        var actor = CreateActor(ability);
        var context = ContextWithBuffs();

        _battleMenuManager.StartSelection(actor, Characters(actor), context);

        Assert.AreSame(context, ability.LastContext);
    }

    // ResolveEnhancedNameは一覧を出した時点で各アビリティにつき1回だけ呼ばれる
    [Test]
    public void StartSelection_ResolveEnhancedNameはアビリティごとに1回だけ呼ばれる()
    {
        var ability = CreateFixedEnhancedAbility("疾風斬り+");
        var actor = CreateActor(ability);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.AreEqual(1, ability.CallCount);
    }

    // contextを省略してStartSelectionを呼ぶと、ResolveEnhancedNameが名前を返すアビリティでも変化なし(EnhancedName=null)になる
    [Test]
    public void StartSelection_contextを省略するとEnhancedNameはnullになる()
    {
        var actor = CreateActor(CreateFixedEnhancedAbility("疾風斬り+"));

        _battleMenuManager.StartSelection(actor, Characters(actor));

        Assert.IsNull(_battleMenuManager.AbilitySelectElements.CurrentValue[0].EnhancedName);
    }

    // contextを省略してStartSelectionを呼ぶと、IsEnhancedはfalseになる
    [Test]
    public void StartSelection_contextを省略するとIsEnhancedはfalseになる()
    {
        var actor = CreateActor(CreateFixedEnhancedAbility("疾風斬り+"));

        _battleMenuManager.StartSelection(actor, Characters(actor));

        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsEnhanced);
    }

    // 実際のBuffConditionalAbilityDataAssetで、必要なバフをまとっていればその組のEnhancedNameが選択肢に設定される
    [Test]
    public void StartSelection_加護中のBuffConditionalアビリティは組のEnhancedNameを持つ()
    {
        var actor = CreateActor(CreateBuffConditionalAbility(_seiryu, "疾風斬り+"));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        Assert.AreEqual("疾風斬り+", _battleMenuManager.AbilitySelectElements.CurrentValue[0].EnhancedName);
    }

    // 実際のBuffConditionalAbilityDataAssetで、必要なバフをまとっていなければ選択肢は変化なしになる
    [Test]
    public void StartSelection_加護が無いBuffConditionalアビリティは変化なしになる()
    {
        var actor = CreateActor(CreateBuffConditionalAbility(_seiryu, "疾風斬り+"));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsEnhanced);
    }

    // 使えない(IsUsable=false)アビリティでも、変化していればEnhancedNameを持つ
    [Test]
    public void StartSelection_使えないアビリティでも変化していればEnhancedNameを持つ()
    {
        // 濡烏の加護が無いので使えないが、青龍の加護で変化はしている
        var ability = CreateBuffConditionalAbility(_seiryu, "疾風斬り+");
        ability.RequiredBuffs = new[] { _nureba };
        var actor = CreateActor(ability);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        var element = _battleMenuManager.AbilitySelectElements.CurrentValue[0];
        Assert.IsFalse(element.IsUsable, "事前条件として使えない選択肢になっていないとこのテストの意味がないため");
        Assert.AreEqual("疾風斬り+", element.EnhancedName);
    }

    // 変化あり/なしが混在するとき、選択肢ごとに対応するアビリティのEnhancedNameが設定される
    [Test]
    public void StartSelection_変化ありなしが混在すると選択肢ごとにEnhancedNameが設定される()
    {
        var actor = CreateActor(
            CreatePlainAbility(),
            CreateBuffConditionalAbility(_seiryu, "疾風斬り+"),
            CreateBuffConditionalAbility(_nureba, "水刃+"),
            CreateFixedEnhancedAbility("技+"));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        CollectionAssert.AreEqual(
            new[] { null, "疾風斬り+", null, "技+" },
            _battleMenuManager.AbilitySelectElements.CurrentValue.Select(e => e.EnhancedName).ToList());
    }

    // 変化しているかどうかは一覧を出した時点のバフで決まり、その後にバフをまとっても選択肢のEnhancedNameは変わらない
    [Test]
    public void StartSelection_一覧を出した後にバフをまとってもEnhancedNameは変わらない()
    {
        var actor = CreateActor(CreateBuffConditionalAbility(_seiryu, "疾風斬り+"));
        var selfBuffs = new FakeBuffState();
        _battleMenuManager.StartSelection(actor, Characters(actor), new FakeAbilityContext(selfBuffs));

        selfBuffs.Add(_seiryu);

        Assert.IsNull(_battleMenuManager.AbilitySelectElements.CurrentValue[0].EnhancedName);
    }

    // StartSelectionをやり直すと、そのとき渡したcontextでEnhancedNameが決め直される(前回の結果が残らない)
    [Test]
    public void StartSelection_やり直すと新しいcontextでEnhancedNameが決め直される()
    {
        var actor = CreateActor(CreateBuffConditionalAbility(_seiryu, "疾風斬り+"));
        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));
        Assert.IsTrue(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsEnhanced, "事前条件として1回目は変化ありになっていないとこのテストの意味がないため");

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsEnhanced);
    }

    // 変化している選択肢を確定しても、OnSelectionConfirmedには元のAbilityDataAssetがそのまま渡される
    [Test]
    public void Confirm_変化している選択肢を確定すると元のアビリティが確定される()
    {
        var ability = CreateBuffConditionalAbility(_seiryu, "疾風斬り+");
        var actor = CreateActor(ability);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs(_seiryu));

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(ability, confirmed.Value.Ability);
    }

    // 変化している選択肢を確定すると、LastConfirmedAbilityは元のAbilityDataAssetになる
    [Test]
    public void Confirm_変化している選択肢を確定するとLastConfirmedAbilityは元のアビリティになる()
    {
        var ability = CreateBuffConditionalAbility(_seiryu, "疾風斬り+");
        var actor = CreateActor(ability);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs(_seiryu));

        _battleMenuManager.Confirm(0, 0);

        Assert.AreSame(ability, _battleMenuManager.LastConfirmedAbility);
    }

    // 変化していても使えない選択肢は、従来どおりConfirmで確定できない(変化の有無は使用可否に影響しない)
    [Test]
    public void Confirm_変化していても使えない選択肢は確定できない()
    {
        var ability = CreateBuffConditionalAbility(_seiryu, "疾風斬り+");
        ability.RequiredBuffs = new[] { _nureba };
        var actor = CreateActor(ability);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs(_seiryu));

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsFalse(fired);
    }

    AbilityDataAsset CreatePlainAbility()
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        return ability;
    }

    FixedEnhancedAbilityDataAsset CreateFixedEnhancedAbility(string enhancedName)
    {
        var ability = ScriptableObject.CreateInstance<FixedEnhancedAbilityDataAsset>();
        ability.Target = AbilityTarget.Single;
        ability.EnhancedNameToReturn = enhancedName;
        _created.Add(ability);
        return ability;
    }

    BuffConditionalAbilityDataAsset CreateBuffConditionalAbility(BuffDataAsset requiredBuff, string enhancedName)
    {
        var ability = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ability.Target = AbilityTarget.Single;
        ability.AttackCount = 3;
        ability.MotionStateName = "Base";
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>
        {
            new BuffConditionalAbilityDataAsset.BuffCondition
            {
                RequiredBuff = requiredBuff,
                AttackCount = 4,
                MotionStateName = "Enhanced",
                EnhancedName = enhancedName,
            },
        };
        _created.Add(ability);
        return ability;
    }

    BuffDataAsset CreateBuff(string name)
    {
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = name;
        // OnValidateはCreateInstanceでは自動実行されずIdが空のままになる。
        // Idが全部空だと「どのバフでもHasBuffが一致する」状態になりテストが無意味になるため、明示的に採番する
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(buff, null);
        _created.Add(buff);
        return buff;
    }

    static CharacterStatus CreateActor(params AbilityDataAsset[] abilities)
    {
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        actor.Abilities = abilities.ToList();
        return actor;
    }

    static CharacterStatus CreateCharacter(string id, CharacterTeam team)
    {
        return new CharacterStatus(id, id, null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
    }

    static List<CharacterStatus> Characters(params CharacterStatus[] characters) => characters.ToList();

    static FakeAbilityContext ContextWithBuffs(params BuffDataAsset[] selfBuffs) =>
        new FakeAbilityContext(new FakeBuffState(selfBuffs));

    // contextの中身によらず決まった表示名を返し、呼ばれた回数と渡されたcontextを記録する派生アビリティ
    // (ResolveEnhancedNameが仮想メソッドとして、StartSelectionのcontextで呼ばれていることの確認用)
    class FixedEnhancedAbilityDataAsset : AbilityDataAsset
    {
        public string EnhancedNameToReturn;
        public int CallCount;
        public IAbilityContext LastContext;

        public override string ResolveEnhancedName(IAbilityContext context)
        {
            CallCount++;
            LastContext = context;
            return EnhancedNameToReturn;
        }
    }

    // 後からバフを追加できる(=一覧を出した後のバフ状態の変化を模擬できる)バフ状態
    class FakeBuffState : ICharacterBuffState
    {
        readonly HashSet<string> _buffIds = new();

        public FakeBuffState(params BuffDataAsset[] buffs)
        {
            foreach (var buff in buffs)
            {
                Add(buff);
            }
        }

        public void Add(BuffDataAsset buff) => _buffIds.Add(buff.Id);

        public bool HasBuff(string buffId) => _buffIds.Contains(buffId);
        public bool HasDebuff(string debuffId) => false;
        public int BuffCount => _buffIds.Count;
        public int DebuffCount => 0;
        public int CountBuffsByCategory(BuffCategory category) => 0;
        public int CountDebuffsByCategory(DebuffCategory category) => 0;
    }

    class FakeAbilityContext : IAbilityContext
    {
        public FakeAbilityContext(ICharacterBuffState self)
        {
            Self = self;
        }

        public ICharacterBuffState Self { get; }
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
