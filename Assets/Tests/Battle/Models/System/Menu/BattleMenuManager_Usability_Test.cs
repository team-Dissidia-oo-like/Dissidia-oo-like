using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// BattleMenuManagerのアビリティ使用可否(StartSelectionでの判定・使えない選択肢でのConfirm無視)を検証する(D-145・D-146)。
[TestFixture]
public class BattleMenuManager_Usability_Test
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

    // 必要なバフの無いアビリティは、contextを渡したStartSelectionで使える(IsUsable=true)選択肢になる
    [Test]
    public void StartSelection_必要なバフの無いアビリティは使える選択肢になる()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.IsTrue(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable);
    }

    // 必要なバフをまとっていないアビリティは、contextを渡したStartSelectionで使えない(IsUsable=false)選択肢になる
    [Test]
    public void StartSelection_必要なバフをまとっていないアビリティは使えない選択肢になる()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single, _seiryu));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable);
    }

    // 必要なバフをまとっているアビリティは、contextを渡したStartSelectionで使える(IsUsable=true)選択肢になる
    [Test]
    public void StartSelection_必要なバフをまとっているアビリティは使える選択肢になる()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single, _seiryu));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        Assert.IsTrue(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable);
    }

    // 使える/使えないが混在するとき、選択肢ごとに対応するアビリティの判定結果が設定される(全部同じ値で埋められていない)
    [Test]
    public void StartSelection_使える使えないが混在すると選択肢ごとに判定結果が設定される()
    {
        var actor = CreateActor(
            CreateAbility(AbilityTarget.Single),
            CreateAbility(AbilityTarget.Single, _seiryu),
            CreateAbility(AbilityTarget.Single, _nureba));

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        CollectionAssert.AreEqual(
            new[] { true, true, false },
            _battleMenuManager.AbilitySelectElements.CurrentValue.Select(e => e.IsUsable).ToList());
    }

    // 使えないアビリティも一覧から消えず、元の並び順・Indexのまま選択肢に残る(D-146)
    [Test]
    public void StartSelection_使えないアビリティも一覧から消えず元の並びのまま残る()
    {
        var usable = CreateAbility(AbilityTarget.Single);
        var unusable = CreateAbility(AbilityTarget.Single, _seiryu);
        var actor = CreateActor(unusable, usable);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        var elements = _battleMenuManager.AbilitySelectElements.CurrentValue;
        Assert.AreEqual(2, elements.Count);
        Assert.AreSame(unusable, elements[0].Ability);
        Assert.AreEqual(0, elements[0].Index);
        Assert.AreSame(usable, elements[1].Ability);
        Assert.AreEqual(1, elements[1].Index);
    }

    // contextを省略してStartSelectionを呼ぶと、必要なバフをまとっていなくてもすべての選択肢が使える扱いになる
    [Test]
    public void StartSelection_contextを省略するとすべての選択肢が使える扱いになる()
    {
        var actor = CreateActor(
            CreateAbility(AbilityTarget.Single),
            CreateAbility(AbilityTarget.Single, _seiryu));

        _battleMenuManager.StartSelection(actor, Characters(actor));

        Assert.IsTrue(_battleMenuManager.AbilitySelectElements.CurrentValue.All(e => e.IsUsable));
    }

    // contextを省略した場合、必要なバフをまとっていないアビリティでもConfirmで確定できる
    [Test]
    public void Confirm_contextを省略していれば必要なバフが無いアビリティでも確定できる()
    {
        var ability = CreateAbility(AbilityTarget.Single, _seiryu);
        var actor = CreateActor(ability);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy));

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(ability, confirmed.Value.Ability);
    }

    // IsUsableは仮想メソッドであり、派生クラスが上書きした判定(必要なバフが空でも使えない)が選択肢に反映される(D-145の「覆すなら」)
    [Test]
    public void StartSelection_IsUsableを上書きした派生アビリティの判定が選択肢に反映される()
    {
        var ability = ScriptableObject.CreateInstance<NeverUsableAbilityDataAsset>();
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        var actor = CreateActor(ability);

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());

        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable);
    }

    // 使えるかどうかは一覧が出た時点(StartSelection)のバフで決まり、その後にバフをまとっても選択肢の判定は変わらない
    [Test]
    public void StartSelection_一覧を出した後にバフをまとっても選択肢の判定は変わらない()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single, _seiryu));
        var selfBuffs = new FakeBuffState();
        _battleMenuManager.StartSelection(actor, Characters(actor), new FakeAbilityContext(selfBuffs));

        selfBuffs.Add(_seiryu);

        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable);
    }

    // StartSelectionをやり直すと、そのとき渡したcontextで判定し直される(前回の判定結果が残らない)
    [Test]
    public void StartSelection_やり直すと新しいcontextで判定し直される()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single, _seiryu));
        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs());
        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable, "事前条件として1回目は使えない判定になっていないとこのテストの意味がないため");

        _battleMenuManager.StartSelection(actor, Characters(actor), ContextWithBuffs(_seiryu));

        Assert.IsTrue(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable);
    }

    // 使えない選択肢でConfirmしても、OnSelectionConfirmedは発火しない(D-146)
    [Test]
    public void Confirm_使えない選択肢ではOnSelectionConfirmedが発火しない()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single, _seiryu));
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs());

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsFalse(fired);
    }

    // 使えない選択肢でConfirmしても、アビリティ一覧は消えずに残る(確定時の一覧クリアが起きない)
    [Test]
    public void Confirm_使えない選択肢ではアビリティ一覧が消えない()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single, _seiryu));
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs());

        _battleMenuManager.Confirm(0, 0);

        Assert.AreEqual(1, _battleMenuManager.AbilitySelectElements.CurrentValue.Count);
    }

    // 使えない選択肢でConfirmしても、LastConfirmedAbility(直近に確定したアビリティ)は更新されない
    [Test]
    public void Confirm_使えない選択肢ではLastConfirmedAbilityが更新されない()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single, _seiryu));
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs());

        _battleMenuManager.Confirm(0, 0);

        Assert.IsNull(_battleMenuManager.LastConfirmedAbility);
    }

    // 使えないSingleAllyの選択肢でConfirmしても、味方選択(State B)へ遷移しない
    [Test]
    public void Confirm_使えないSingleAllyの選択肢では味方選択へ遷移しない()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.SingleAlly, _seiryu));
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs());

        _battleMenuManager.Confirm(0, 0);

        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // 必要なバフをまとっていて使える選択肢は、従来どおりConfirmでその場で確定できる
    [Test]
    public void Confirm_必要なバフをまとっていて使える選択肢は確定できる()
    {
        var ability = CreateAbility(AbilityTarget.Single, _seiryu);
        var actor = CreateActor(ability);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs(_seiryu));

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(ability, confirmed.Value.Ability);
        Assert.AreSame(enemy, confirmed.Value.EnemyTarget);
    }

    // 使えない選択肢と使える選択肢が混在するとき、使える選択肢のIndexを指定すればそのアビリティで確定できる
    [Test]
    public void Confirm_混在する一覧で使える選択肢を指定するとそのアビリティで確定できる()
    {
        var unusable = CreateAbility(AbilityTarget.Single, _seiryu);
        var usable = CreateAbility(AbilityTarget.Single);
        var actor = CreateActor(unusable, usable);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs());

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(1, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(usable, confirmed.Value.Ability);
    }

    // 使えない選択肢でConfirmが無視された後も選択は続いており、続けて使える選択肢でConfirmすれば確定できる
    [Test]
    public void Confirm_使えない選択肢で無視された後に使える選択肢で確定できる()
    {
        var unusable = CreateAbility(AbilityTarget.Single, _seiryu);
        var usable = CreateAbility(AbilityTarget.Single);
        var actor = CreateActor(unusable, usable);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), ContextWithBuffs());
        _battleMenuManager.Confirm(0, 0);

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(1, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(usable, confirmed.Value.Ability);
    }

    // 一覧を出した時点で使えなかった選択肢は、その後にバフをまとってもConfirmで確定できない(判定は一覧を出した時点の1回だけ)
    [Test]
    public void Confirm_一覧を出した後にバフをまとっても使えなかった選択肢は確定できない()
    {
        var actor = CreateActor(CreateAbility(AbilityTarget.Single, _seiryu));
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        var selfBuffs = new FakeBuffState();
        _battleMenuManager.StartSelection(actor, Characters(actor, enemy), new FakeAbilityContext(selfBuffs));
        selfBuffs.Add(_seiryu);

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsFalse(fired);
    }

    AbilityDataAsset CreateAbility(AbilityTarget target, params BuffDataAsset[] requiredBuffs)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = target;
        ability.RequiredBuffs = requiredBuffs;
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

    // 常に使えない判定を返す派生アビリティ(IsUsableが仮想メソッドとして呼ばれていることの確認用)
    class NeverUsableAbilityDataAsset : AbilityDataAsset
    {
        public override bool IsUsable(IAbilityContext context) => false;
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
