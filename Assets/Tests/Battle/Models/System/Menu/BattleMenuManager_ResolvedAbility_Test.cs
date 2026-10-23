using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// BattleMenuManager.StartSelectionが各選択肢にすり替わり先のアビリティ(ResolvedAbility)を設定することを検証する(ticket-265)。
// 仕様: 使用可否・表示名と同じタイミング(一覧を出した時点、1回だけ)でability.ResolveVariant(context)を渡す。
// contextがnullならAbilityそのもの。選択肢のAbility・確定(OnSelectionConfirmed・LastConfirmedAbility)は元の(すり替わる前の)アビリティのまま。
[TestFixture]
public class BattleMenuManager_ResolvedAbility_Test
{
    List<Object> _created;
    BattleMenuManager _battleMenuManager;
    BuffDataAsset _seiryu;
    BuffDataAsset _nureba;
    AbilityDataAsset _seiryuVariant;
    AbilityDataAsset _nurebaVariant;

    [SetUp]
    public void Setup()
    {
        _created = new List<Object>();
        _battleMenuManager = new BattleMenuManager();
        _seiryu = CreateBuff("青龍の加護");
        _nureba = CreateBuff("濡烏の加護");
        _seiryuVariant = CreatePlainAbility("憑依斬(青龍)");
        _nurebaVariant = CreatePlainAbility("憑依斬(濡鳥)");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // ResolveVariantが別のアビリティを返すとき、選択肢のResolvedAbilityはそのアビリティになる
    [Test]
    public void StartSelection_すり替わるアビリティの選択肢のResolvedAbilityはすり替わり先になる()
    {
        var actor = CreateActor(CreateFixedVariantAbility(_nurebaVariant));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.AreSame(_nurebaVariant, _battleMenuManager.AbilitySelectElements.CurrentValue[0].ResolvedAbility);
    }

    // すり替わるアビリティの選択肢でも、Abilityは元の(すり替わる前の)アビリティのままになる
    [Test]
    public void StartSelection_すり替わるアビリティの選択肢のAbilityは元のアビリティのままになる()
    {
        var ability = CreateFixedVariantAbility(_nurebaVariant);
        var actor = CreateActor(ability);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.AreSame(ability, _battleMenuManager.AbilitySelectElements.CurrentValue[0].Ability);
    }

    // すり替わりの仕組みを持たない土台のアビリティの選択肢は、ResolvedAbilityがAbilityと同じになる
    [Test]
    public void StartSelection_土台のアビリティの選択肢のResolvedAbilityはAbilityと同じになる()
    {
        var ability = CreatePlainAbility("斬撃");
        var actor = CreateActor(ability);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_nureba));

        Assert.AreSame(ability, _battleMenuManager.AbilitySelectElements.CurrentValue[0].ResolvedAbility);
    }

    // ResolveVariantには、StartSelectionに渡したcontextがそのまま渡される
    [Test]
    public void StartSelection_ResolveVariantに渡したcontextが渡される()
    {
        var ability = CreateFixedVariantAbility(_nurebaVariant);
        var actor = CreateActor(ability);
        var context = ContextWithBuffs();

        _battleMenuManager.StartSelection(actor, Characters(actor), context);

        Assert.AreSame(context, ability.LastContext);
    }

    // ResolveVariantは一覧を出した時点で各アビリティにつき1回だけ呼ばれる
    [Test]
    public void StartSelection_ResolveVariantはアビリティごとに1回だけ呼ばれる()
    {
        var ability = CreateFixedVariantAbility(_nurebaVariant);
        var actor = CreateActor(ability);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.AreEqual(1, ability.CallCount);
    }

    // contextを省略してStartSelectionを呼ぶと、ResolveVariantが別のアビリティを返すものでもResolvedAbilityはAbilityそのものになる
    [Test]
    public void StartSelection_contextを省略するとResolvedAbilityはAbilityそのものになる()
    {
        var ability = CreateFixedVariantAbility(_nurebaVariant);
        var actor = CreateActor(ability);

        _battleMenuManager.StartSelection(actor, Characters(actor));

        Assert.AreSame(ability, _battleMenuManager.AbilitySelectElements.CurrentValue[0].ResolvedAbility);
    }

    // 実際のBuffVariantAbilityDataAssetで、濡烏の加護中ならResolvedAbilityは濡烏の組のアビリティになる
    [Test]
    public void StartSelection_加護中のBuffVariantアビリティのResolvedAbilityは組のアビリティになる()
    {
        var actor = CreateActor(CreateHyoizan());

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_nureba));

        Assert.AreSame(_nurebaVariant, _battleMenuManager.AbilitySelectElements.CurrentValue[0].ResolvedAbility);
    }

    // 実際のBuffVariantAbilityDataAssetで、加護が無ければResolvedAbilityは自分自身(=Ability)になる
    [Test]
    public void StartSelection_加護が無いBuffVariantアビリティのResolvedAbilityはAbilityと同じになる()
    {
        var hyoizan = CreateHyoizan();
        var actor = CreateActor(hyoizan);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.AreSame(hyoizan, _battleMenuManager.AbilitySelectElements.CurrentValue[0].ResolvedAbility);
    }

    // 実際のBuffVariantAbilityDataAssetで、加護中の選択肢は使用可・変化後の名前はすり替わり先の名前になる(3つが同じcontextで揃う)
    [Test]
    public void StartSelection_加護中のBuffVariantアビリティは使えて表示名はすり替わり先のNameになる()
    {
        var actor = CreateActor(CreateHyoizan());

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        var element = _battleMenuManager.AbilitySelectElements.CurrentValue[0];
        Assert.IsTrue(element.IsUsable);
        Assert.AreEqual("憑依斬(青龍)", element.EnhancedName);
    }

    // 実際のBuffVariantAbilityDataAssetで、加護が無い選択肢は使えず変化なしになる
    [Test]
    public void StartSelection_加護が無いBuffVariantアビリティは使えず変化なしになる()
    {
        var actor = CreateActor(CreateHyoizan());

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        var element = _battleMenuManager.AbilitySelectElements.CurrentValue[0];
        Assert.IsFalse(element.IsUsable);
        Assert.IsFalse(element.IsEnhanced);
    }

    // すり替わるもの・すり替わらないものが混在するとき、選択肢ごとに対応するResolvedAbilityが設定される
    [Test]
    public void StartSelection_混在すると選択肢ごとにResolvedAbilityが設定される()
    {
        var plain = CreatePlainAbility("斬撃");
        var hyoizan = CreateHyoizan();
        var actor = CreateActor(plain, hyoizan);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_nureba));

        CollectionAssert.AreEqual(
            new[] { plain, _nurebaVariant },
            _battleMenuManager.AbilitySelectElements.CurrentValue.Select(e => e.ResolvedAbility).ToList());
    }

    // すり替わり先は一覧を出した時点のバフで決まり、その後にバフをまとっても選択肢のResolvedAbilityは変わらない
    [Test]
    public void StartSelection_一覧を出した後にバフをまとってもResolvedAbilityは変わらない()
    {
        var hyoizan = CreateHyoizan();
        var actor = CreateActor(hyoizan);
        var selfBuffs = new FakeBuffState();
        _battleMenuManager.StartSelection(actor, Characters(actor), new FakeAbilityContext(selfBuffs));

        selfBuffs.Add(_nureba);

        Assert.AreSame(hyoizan, _battleMenuManager.AbilitySelectElements.CurrentValue[0].ResolvedAbility);
    }

    // StartSelectionをやり直すと、そのとき渡したcontextでResolvedAbilityが決め直される(前回の結果が残らない)
    [Test]
    public void StartSelection_やり直すと新しいcontextでResolvedAbilityが決め直される()
    {
        var actor = CreateActor(CreateHyoizan());
        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_nureba));
        Assert.AreSame(_nurebaVariant, _battleMenuManager.AbilitySelectElements.CurrentValue[0].ResolvedAbility, "事前条件として1回目は濡烏の組にすり替わっていないとこのテストの意味がないため");

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        Assert.AreSame(_seiryuVariant, _battleMenuManager.AbilitySelectElements.CurrentValue[0].ResolvedAbility);
    }

    // すり替わる選択肢を確定しても、OnSelectionConfirmedには元の(すり替わる前の)アビリティが渡される
    [Test]
    public void Confirm_すり替わる選択肢を確定すると元のアビリティが確定される()
    {
        var hyoizan = CreateHyoizan();
        var actor = CreateActor(hyoizan);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs(_nureba));

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue, "事前条件として確定されていないとこのテストの意味がないため");
        Assert.AreSame(hyoizan, confirmed.Value.Ability);
    }

    // すり替わる選択肢を確定すると、LastConfirmedAbilityは元の(すり替わる前の)アビリティになる
    [Test]
    public void Confirm_すり替わる選択肢を確定するとLastConfirmedAbilityは元のアビリティになる()
    {
        var hyoizan = CreateHyoizan();
        var actor = CreateActor(hyoizan);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs(_nureba));

        _battleMenuManager.Confirm(0, 0);

        Assert.AreSame(hyoizan, _battleMenuManager.LastConfirmedAbility);
    }

    // 味方選択(SingleAlly)を経て確定しても、OnSelectionConfirmedには元の(すり替わる前の)アビリティが渡される
    [Test]
    public void ConfirmAlly_すり替わる選択肢を味方選択を経て確定すると元のアビリティが確定される()
    {
        var hyoizan = CreateHyoizan();
        hyoizan.Target = AbilityTarget.SingleAlly;
        var actor = CreateActor(hyoizan);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs(_nureba));

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);
        _battleMenuManager.ConfirmAlly(0);

        Assert.IsTrue(confirmed.HasValue, "事前条件として確定されていないとこのテストの意味がないため");
        Assert.AreSame(hyoizan, confirmed.Value.Ability);
    }

    // 加護が無く使えないBuffVariantアビリティの選択肢は、従来どおりConfirmで確定できない
    [Test]
    public void Confirm_加護が無いBuffVariantアビリティは確定できない()
    {
        var actor = CreateActor(CreateHyoizan());
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs());

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsFalse(fired);
    }

    // ---- helpers ----

    AbilityDataAsset CreatePlainAbility(string name)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = name;
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        return ability;
    }

    FixedVariantAbilityDataAsset CreateFixedVariantAbility(AbilityDataAsset variant)
    {
        var ability = ScriptableObject.CreateInstance<FixedVariantAbilityDataAsset>();
        ability.Name = "固定すり替え";
        ability.Target = AbilityTarget.Single;
        ability.VariantToReturn = variant;
        _created.Add(ability);
        return ability;
    }

    // 濡烏の加護→憑依斬(濡鳥)、青龍の加護→憑依斬(青龍)にすり替わる憑依斬
    BuffVariantAbilityDataAsset CreateHyoizan()
    {
        var ability = ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>();
        ability.Name = "憑依斬";
        ability.Target = AbilityTarget.Single;
        ability.Variants = new List<BuffVariantAbilityDataAsset.Variant>
        {
            new BuffVariantAbilityDataAsset.Variant { RequiredBuff = _nureba, Ability = _nurebaVariant },
            new BuffVariantAbilityDataAsset.Variant { RequiredBuff = _seiryu, Ability = _seiryuVariant },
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

    // contextの中身によらず決まったアビリティへすり替わり、呼ばれた回数と渡されたcontextを記録する派生アビリティ
    // (ResolveVariantが仮想メソッドとして、StartSelectionのcontextで呼ばれていることの確認用)
    class FixedVariantAbilityDataAsset : AbilityDataAsset
    {
        public AbilityDataAsset VariantToReturn;
        public int CallCount;
        public IAbilityContext LastContext;

        public override AbilityDataAsset ResolveVariant(IAbilityContext context)
        {
            CallCount++;
            LastContext = context;
            return VariantToReturn;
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
