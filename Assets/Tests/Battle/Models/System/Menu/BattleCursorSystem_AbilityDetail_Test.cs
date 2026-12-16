using System.Collections.Generic;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// BattleCursorSystem.IsShowingAbilityDetail(アビリティの詳細説明を出すべき状態か)を検証する(ticket-262)。
// 「左入力(Aキー)を押している」「State Aである」「アビリティ一覧が1件以上ある」の3条件がすべて成り立つときだけtrueになる。
[TestFixture]
public class BattleCursorSystem_AbilityDetail_Test : InputTestFixture
{
    Keyboard _keyboard;
    List<Object> _created;

    AbilityDataAsset _singleAbility;
    AbilityDataAsset _singleAllyAbility;
    AbilityDataAsset _allAbility;

    CharacterStatus _actor;
    CharacterStatus _ally;
    CharacterStatus _enemy0;
    CharacterStatus _enemy1;

    BattleInput _battleInput;
    BattleMenuManager _battleMenuManager;
    BattleCursorSystem _battleCursorSystem;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _created = new List<Object>();

        // Ability構成: index0=Single, index1=SingleAlly, index2=All
        _singleAbility = CreateAbility(AbilityTarget.Single);
        _singleAllyAbility = CreateAbility(AbilityTarget.SingleAlly);
        _allAbility = CreateAbility(AbilityTarget.All);

        _actor = CreateCharacter("actor", CharacterTeam.Player);
        _ally = CreateCharacter("ally", CharacterTeam.Player);
        _enemy0 = CreateCharacter("enemy0", CharacterTeam.Enemy);
        _enemy1 = CreateCharacter("enemy1", CharacterTeam.Enemy);
        _actor.Abilities = new List<AbilityDataAsset> { _singleAbility, _singleAllyAbility, _allAbility };

        _battleMenuManager = new BattleMenuManager();
        _battleMenuManager.StartSelection(_actor, AllCharacters());

        _battleInput = new BattleInput();
        _battleCursorSystem = new BattleCursorSystem(_battleInput, _battleMenuManager);
    }

    public override void TearDown()
    {
        _battleInput?.Dispose();
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        base.TearDown();
    }

    // 何も入力していない構築直後は、IsShowingAbilityDetailはfalse(初期値false)
    [Test]
    public void 構築直後_IsShowingAbilityDetailはfalse()
    {
        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // State Aでアビリティ一覧があるときにAキーを押している間は、IsShowingAbilityDetailがtrueになる
    [Test]
    public void StateAで一覧があるときAを押すとtrueになる()
    {
        Press(_keyboard.aKey);

        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aキーを押してから離すと、IsShowingAbilityDetailはfalseに戻る
    [Test]
    public void Aを離すとfalseに戻る()
    {
        Press(_keyboard.aKey);
        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue, "事前条件としてAを押した時点でtrueになっていないとこのテストの意味がないため");

        Release(_keyboard.aKey);

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Dキー(右入力)だけを押しても、IsShowingAbilityDetailはfalseのまま(右入力は何もしない)
    [Test]
    public void Dだけを押してもfalseのまま()
    {
        Press(_keyboard.dKey);

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Wキー(上入力)だけを押しても、IsShowingAbilityDetailはfalseのまま(左入力以外では出ない)
    [Test]
    public void Wだけを押してもfalseのまま()
    {
        Press(_keyboard.wKey);

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // AとDを同時に押すと、WASD合成入力で左右が打ち消し合い左入力が無い扱いになるため、IsShowingAbilityDetailはfalse
    [Test]
    public void AとDを同時に押すと左右が打ち消し合いfalseになる()
    {
        Press(_keyboard.aKey);
        Press(_keyboard.dKey);

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // AとDを同時に押した状態からDだけを離すと、左入力だけが残るためIsShowingAbilityDetailがtrueに戻る
    [Test]
    public void AとDの同時押しからDを離すとtrueに戻る()
    {
        Press(_keyboard.aKey);
        Press(_keyboard.dKey);
        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue, "事前条件としてA+D同時押しでfalseになっていないとこのテストの意味がないため");

        Release(_keyboard.dKey);

        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aを押したままWを押しても(左上の斜め入力)、左入力は続いているためIsShowingAbilityDetailはtrueのまま
    [Test]
    public void Aを押したままWを押してもtrueのまま()
    {
        Press(_keyboard.aKey);

        Press(_keyboard.wKey);

        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // アビリティを1つも持たない手番キャラ(一覧が空)のときは、Aを押してもIsShowingAbilityDetailはfalse
    [Test]
    public void アビリティ一覧が空のときはAを押してもfalse()
    {
        _actor.Abilities = new List<AbilityDataAsset>();
        _battleMenuManager.StartSelection(_actor, AllCharacters());
        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件として一覧が空になっていないとこのテストの意味がないため");

        Press(_keyboard.aKey);

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // State B(味方選択中)でAを押しても、IsShowingAbilityDetailはfalse
    [Test]
    public void StateBでAを押してもfalse()
    {
        EnterAllySelectState();

        Press(_keyboard.aKey);

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aを押したままState Bへ遷移すると、IsShowingAbilityDetailはfalseになる
    [Test]
    public void Aを押したままStateBへ遷移するとfalseになる()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        Press(_keyboard.aKey);
        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue, "事前条件としてState AでAを押した時点でtrueになっていないとこのテストの意味がないため");

        PressAndRelease(_keyboard.enterKey); // State Bへ遷移
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "事前条件としてState Bへ遷移していないとこのテストの意味がないため");

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aを押したままState Bへ遷移し、Aを押したままCancelでState Aへ戻ると、IsShowingAbilityDetailは再びtrueになる
    [Test]
    public void Aを押したままStateBからキャンセルでStateAへ戻るとtrueになる()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        Press(_keyboard.aKey);
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移
        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue, "事前条件としてState Bでfalseになっていないとこのテストの意味がないため");

        PressAndRelease(_keyboard.escapeKey); // CancelAllySelectでState Aへ戻る

        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // State BでAを押したままState Aへ戻った後にAを離すと、IsShowingAbilityDetailはfalseになる
    [Test]
    public void StateAへ戻った後にAを離すとfalseになる()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        Press(_keyboard.aKey);
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移
        PressAndRelease(_keyboard.escapeKey); // State Aへ戻る

        Release(_keyboard.aKey);

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aを押したままSingleのアビリティを確定して一覧が空になると、IsShowingAbilityDetailはfalseになる
    [Test]
    public void Aを押したまま確定して一覧が空になるとfalseになる()
    {
        Press(_keyboard.aKey);

        PressAndRelease(_keyboard.enterKey); // Ability 0(Single)で確定 → 一覧クリア
        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件として確定で一覧が空になっていないとこのテストの意味がないため");

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aを押したままState Bで味方を確定して一覧が空になると、IsShowingAbilityDetailはfalseのまま(State Aへ戻っても一覧が空)
    [Test]
    public void Aを押したままStateBで確定して一覧が空になるとfalseになる()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        Press(_keyboard.aKey);
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移

        PressAndRelease(_keyboard.enterKey); // 味方を確定 → 一覧クリア・State Aへ戻る
        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue, "事前条件としてState Aへ戻っていないとこのテストの意味がないため");
        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件として確定で一覧が空になっていないとこのテストの意味がないため");

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aを押したまま確定して一覧が空になった後、Aを押したまま次の手番で一覧が出ると、IsShowingAbilityDetailは再びtrueになる
    [Test]
    public void Aを押したまま次の手番で一覧が出るとtrueになる()
    {
        Press(_keyboard.aKey);
        PressAndRelease(_keyboard.enterKey); // 確定 → 一覧クリア
        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue, "事前条件として一覧が空でfalseになっていないとこのテストの意味がないため");

        _battleMenuManager.StartSelection(_actor, AllCharacters()); // 次の手番

        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aを押したままでも、Sによるアビリティカーソル移動は今まで通り動く
    [Test]
    public void Aを押したままSを押すとアビリティカーソルが動く()
    {
        Press(_keyboard.aKey);

        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // Aを押したままでも、Wによるアビリティカーソル移動は今まで通り動く
    [Test]
    public void Aを押したままWを押すとアビリティカーソルが上に動く()
    {
        PressAndRelease(_keyboard.sKey); // 0 -> 1
        Press(_keyboard.aKey);

        PressAndRelease(_keyboard.wKey); // 1 -> 0

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // Aを押したままアビリティカーソルを動かしても、Aを押し続けている限りIsShowingAbilityDetailはtrueのまま
    [Test]
    public void Aを押したままカーソルを動かしてもtrueのまま()
    {
        Press(_keyboard.aKey);

        PressAndRelease(_keyboard.sKey);

        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // Aを押したままでも、Eによる敵ターゲットカーソル移動は今まで通り動く
    [Test]
    public void Aを押したままEを押すと敵ターゲットカーソルが動く()
    {
        Press(_keyboard.aKey);

        PressAndRelease(_keyboard.eKey);

        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // Aを押したままでも、Qによる敵ターゲットカーソル移動は今まで通り動く
    [Test]
    public void Aを押したままQを押すと敵ターゲットカーソルが戻る()
    {
        PressAndRelease(_keyboard.eKey); // 0 -> 1
        Press(_keyboard.aKey);

        PressAndRelease(_keyboard.qKey); // 1 -> 0

        Assert.AreEqual(0, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // Aを押したままでも、決定(Enter)で今まで通りOnSelectionConfirmedが発火する
    [Test]
    public void Aを押したままEnterを押すと確定される()
    {
        Press(_keyboard.aKey);

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(_singleAbility, confirmed.Value.Ability);
    }

    // Aを押したままDを押しても(左右の打ち消し)、アビリティ・敵ターゲットのどちらのカーソルも動かない
    [Test]
    public void Aを押したままDを押してもカーソルは動かない()
    {
        Press(_keyboard.aKey);

        PressAndRelease(_keyboard.dKey);

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
        Assert.AreEqual(0, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // 選択中のアビリティが使えない(IsUsable=false)ものでも、Aを押せばIsShowingAbilityDetailはtrueになる(使用可否によらず表示対象)
    [Test]
    public void 使えないアビリティを選択中でもAを押すとtrueになる()
    {
        var unusable = ScriptableObject.CreateInstance<NeverUsableAbilityDataAsset>();
        unusable.Target = AbilityTarget.Single;
        _created.Add(unusable);
        _actor.Abilities = new List<AbilityDataAsset> { unusable };
        _battleMenuManager.StartSelection(_actor, AllCharacters(), new NullAbilityContext());
        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable, "事前条件として選択中のアビリティが使えない判定になっていないとこのテストの意味がないため");

        Press(_keyboard.aKey);

        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // 使えないアビリティでAを押したままEnterを押すと、確定が無視され一覧が残るため、IsShowingAbilityDetailはtrueのまま
    [Test]
    public void 使えないアビリティでAを押したままEnterを押してもtrueのまま()
    {
        var unusable = ScriptableObject.CreateInstance<NeverUsableAbilityDataAsset>();
        unusable.Target = AbilityTarget.Single;
        _created.Add(unusable);
        _actor.Abilities = new List<AbilityDataAsset> { unusable };
        _battleMenuManager.StartSelection(_actor, AllCharacters(), new NullAbilityContext());
        Press(_keyboard.aKey);

        PressAndRelease(_keyboard.enterKey);
        Assert.AreEqual(1, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件として使えないアビリティの確定が無視され一覧が残っていないとこのテストの意味がないため");

        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    void EnterAllySelectState()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "事前条件としてState Bへ遷移していないとこのテストの意味がないため");
    }

    void PressAndRelease(ButtonControl key)
    {
        Press(key);
        Release(key);
    }

    List<CharacterStatus> AllCharacters() => new() { _actor, _ally, _enemy0, _enemy1 };

    AbilityDataAsset CreateAbility(AbilityTarget target)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = target;
        _created.Add(ability);
        return ability;
    }

    static CharacterStatus CreateCharacter(string id, CharacterTeam team)
    {
        return new CharacterStatus(id, id, null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
    }

    // 常に使えない判定を返すアビリティ(使用可否によらず詳細説明の表示対象になることの確認用)
    class NeverUsableAbilityDataAsset : AbilityDataAsset
    {
        public override bool IsUsable(IAbilityContext context) => false;
    }

    // NeverUsableAbilityDataAssetはcontextを参照しないため、中身を持たないcontextで足りる。
    // StartSelectionはcontextがnullだと使用可否を判定せず全部使える扱いにするため、非nullのものを渡す必要がある
    class NullAbilityContext : IAbilityContext
    {
        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
