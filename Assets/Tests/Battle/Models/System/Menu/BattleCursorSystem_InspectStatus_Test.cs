using System.Collections.Generic;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// BattleCursorSystem.IsInspectingStatus(バフ・デバフ確認画面にすべき状態か)と、確認中のアビリティ操作の停止を検証する(ticket-274)。
// 仕様(Spec-Documents システム/バフ・デバフ確認.md・設計判断 D-183):
// 「右入力(Dキー)を押している」「State Aである」「アビリティ一覧が1件以上ある」の3条件がすべて成り立つときだけtrueになり、
// 確認中はW/S・Enter・Q/Eをすべて無視する。確認を終えるとアビリティカーソル・敵ターゲットカーソルは確認前の位置のまま。
[TestFixture]
public class BattleCursorSystem_InspectStatus_Test : InputTestFixture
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

    // ---- IsInspectingStatus の条件 ----

    // 何も入力していない構築直後は、IsInspectingStatusはfalse
    [Test]
    public void 構築直後_IsInspectingStatusはfalse()
    {
        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // State Aでアビリティ一覧があるときにDキーを押している間は、IsInspectingStatusがtrueになる
    [Test]
    public void StateAで一覧があるときDを押すとtrueになる()
    {
        Press(_keyboard.dKey);

        Assert.IsTrue(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // Dキーを押してから離すと、IsInspectingStatusはfalseに戻る
    [Test]
    public void Dを離すとfalseに戻る()
    {
        Press(_keyboard.dKey);
        Assert.IsTrue(_battleCursorSystem.IsInspectingStatus.CurrentValue, "事前条件としてDを押した時点でtrueになっていないとこのテストの意味がないため");

        Release(_keyboard.dKey);

        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // Aキー(左入力)だけを押しても、IsInspectingStatusはfalseのまま
    [Test]
    public void Aだけを押してもfalseのまま()
    {
        Press(_keyboard.aKey);

        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // Sキー(下入力)だけを押しても、IsInspectingStatusはfalseのまま(右入力以外では確認画面にならない)
    [Test]
    public void Sだけを押してもfalseのまま()
    {
        Press(_keyboard.sKey);

        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // AとDを同時に押すと左右が打ち消し合うため、IsInspectingStatusはfalse
    [Test]
    public void AとDを同時に押すとIsInspectingStatusはfalse()
    {
        Press(_keyboard.aKey);
        Press(_keyboard.dKey);

        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // AとDを同時に押すと左右が打ち消し合うため、Aの詳細説明(IsShowingAbilityDetail)も出ない
    [Test]
    public void AとDを同時に押すとIsShowingAbilityDetailもfalse()
    {
        Press(_keyboard.aKey);
        Press(_keyboard.dKey);

        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue);
    }

    // AとDの同時押しからAだけを離すと、右入力だけが残るためIsInspectingStatusがtrueになる
    [Test]
    public void AとDの同時押しからAを離すとtrueになる()
    {
        Press(_keyboard.aKey);
        Press(_keyboard.dKey);
        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue, "事前条件としてA+D同時押しでfalseになっていないとこのテストの意味がないため");

        Release(_keyboard.aKey);

        Assert.IsTrue(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // アビリティを1つも持たない手番キャラ(一覧が空)のときは、Dを押してもIsInspectingStatusはfalse
    [Test]
    public void アビリティ一覧が空のときはDを押してもfalse()
    {
        _actor.Abilities = new List<AbilityDataAsset>();
        _battleMenuManager.StartSelection(_actor, AllCharacters());
        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件として一覧が空になっていないとこのテストの意味がないため");

        Press(_keyboard.dKey);

        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // Single確定で一覧が消えた後(演出中・敵の手番に相当)にDを押しても、IsInspectingStatusはfalse
    [Test]
    public void 確定で一覧が消えた後にDを押してもfalse()
    {
        PressAndRelease(_keyboard.enterKey); // Ability 0(Single)で確定 → 一覧クリア
        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件として確定で一覧が空になっていないとこのテストの意味がないため");

        Press(_keyboard.dKey);

        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // State B(味方ターゲット選択中)でDを押しても、IsInspectingStatusはfalse
    [Test]
    public void StateBでDを押してもfalse()
    {
        EnterAllySelectState();

        Press(_keyboard.dKey);

        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // Dを押したまま次の手番が来て一覧が出ると、その時点でIsInspectingStatusがtrueになる
    [Test]
    public void Dを押したまま次の手番で一覧が出るとtrueになる()
    {
        _actor.Abilities = new List<AbilityDataAsset>();
        _battleMenuManager.StartSelection(_actor, AllCharacters());
        Press(_keyboard.dKey);
        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue, "事前条件として一覧が空の間はfalseになっていないとこのテストの意味がないため");

        _actor.Abilities = new List<AbilityDataAsset> { _singleAbility };
        _battleMenuManager.StartSelection(_actor, AllCharacters()); // 次の手番

        Assert.IsTrue(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // Dを押したままState Bに入るとfalseになり、Dを押したままCancelでState Aへ戻ると再びtrueになる
    [Test]
    public void Dを押したままStateBからキャンセルでStateAへ戻るとtrueになる()
    {
        EnterAllySelectState();
        Press(_keyboard.dKey);
        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue, "事前条件としてState Bでfalseになっていないとこのテストの意味がないため");

        PressAndRelease(_keyboard.escapeKey); // CancelAllySelectでState Aへ戻る
        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue, "事前条件としてState Aへ戻っていないとこのテストの意味がないため");

        Assert.IsTrue(_battleCursorSystem.IsInspectingStatus.CurrentValue);
    }

    // ---- 確認中はアビリティ一覧の操作が一切効かない ----

    // 確認中にSを押しても、アビリティカーソルは動かない
    [Test]
    public void 確認中にSを押してもアビリティカーソルは動かない()
    {
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // 確認中にWを押しても、アビリティカーソルは動かない
    [Test]
    public void 確認中にWを押してもアビリティカーソルは動かない()
    {
        PressAndRelease(_keyboard.sKey); // 0 -> 1
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.wKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // 確認中にEnterを押しても、アビリティは確定されない(OnSelectionConfirmedが発火しない)
    [Test]
    public void 確認中にEnterを押してもアビリティは確定されない()
    {
        Press(_keyboard.dKey);
        var confirmedCount = 0;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => confirmedCount++);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(0, confirmedCount);
    }

    // 確認中にEnterを押しても、アビリティ一覧は残ったまま(確定によるクリアが起きない)
    [Test]
    public void 確認中にEnterを押してもアビリティ一覧は残る()
    {
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(3, _battleMenuManager.AbilitySelectElements.CurrentValue.Count);
    }

    // 確認中にSingleAllyのアビリティでEnterを押しても、State Bへ遷移しない
    [Test]
    public void 確認中にSingleAllyでEnterを押してもStateBへ遷移しない()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // 確認中にEを押しても、敵ターゲットカーソルは動かない
    [Test]
    public void 確認中にEを押しても敵ターゲットカーソルは動かない()
    {
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.eKey);

        Assert.AreEqual(0, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // 確認中にQを押しても、敵ターゲットカーソルは動かない
    [Test]
    public void 確認中にQを押しても敵ターゲットカーソルは動かない()
    {
        PressAndRelease(_keyboard.eKey); // 0 -> 1
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.qKey);

        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // ---- 確認を終えた後 ----

    // 確認中にW/S・Q/Eを押してからDを離すと、アビリティカーソルは確認前の位置のまま
    [Test]
    public void 確認を終えるとアビリティカーソルは確認前の位置のまま()
    {
        PressAndRelease(_keyboard.sKey); // 0 -> 1
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.wKey);
        PressAndRelease(_keyboard.wKey);

        Release(_keyboard.dKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // 確認中にW/S・Q/Eを押してからDを離すと、敵ターゲットカーソルは確認前の位置のまま
    [Test]
    public void 確認を終えると敵ターゲットカーソルは確認前の位置のまま()
    {
        PressAndRelease(_keyboard.eKey); // 0 -> 1
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.qKey);
        PressAndRelease(_keyboard.eKey);
        PressAndRelease(_keyboard.qKey);

        Release(_keyboard.dKey);

        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // 確認中にWを押したままDを離しても、その瞬間にアビリティカーソルは動かない(上下の前回値を確認中も更新し続けている)
    [Test]
    public void Wを押したままDを離してもアビリティカーソルは動かない()
    {
        PressAndRelease(_keyboard.sKey); // 0 -> 1
        Press(_keyboard.dKey);
        Press(_keyboard.wKey);

        Release(_keyboard.dKey);
        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue, "事前条件として確認が終わっていないとこのテストの意味がないため");

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // 確認中にSを押したままDを離しても、その瞬間にアビリティカーソルは動かない(上下の前回値を確認中も更新し続けている)
    [Test]
    public void Sを押したままDを離してもアビリティカーソルは動かない()
    {
        Press(_keyboard.dKey);
        Press(_keyboard.sKey);

        Release(_keyboard.dKey);
        Assert.IsFalse(_battleCursorSystem.IsInspectingStatus.CurrentValue, "事前条件として確認が終わっていないとこのテストの意味がないため");

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // 確認を終えた後は、Sで再びアビリティカーソルが動く
    [Test]
    public void 確認を終えた後はSでアビリティカーソルが動く()
    {
        Press(_keyboard.dKey);
        Release(_keyboard.dKey);

        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // 確認を終えた後は、Enterで再びアビリティが確定される
    [Test]
    public void 確認を終えた後はEnterでアビリティが確定される()
    {
        Press(_keyboard.dKey);
        Release(_keyboard.dKey);
        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(_singleAbility, confirmed.Value.Ability);
    }

    // 確認を終えた後は、Eで再び敵ターゲットカーソルが動く
    [Test]
    public void 確認を終えた後はEで敵ターゲットカーソルが動く()
    {
        Press(_keyboard.dKey);
        Release(_keyboard.dKey);

        PressAndRelease(_keyboard.eKey);

        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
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
}
