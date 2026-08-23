using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

[TestFixture]
public class BattleCursorSystem_Test : InputTestFixture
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

        // Ability構成: index0=Single(対象2件), index1=SingleAlly(対象2件), index2=All(対象0件)
        _singleAbility = CreateAbility(AbilityTarget.Single);
        _singleAllyAbility = CreateAbility(AbilityTarget.SingleAlly);
        _allAbility = CreateAbility(AbilityTarget.All);

        _actor = CreateCharacter("actor", CharacterTeam.Player);
        _ally = CreateCharacter("ally", CharacterTeam.Player);
        _enemy0 = CreateCharacter("enemy0", CharacterTeam.Enemy);
        _enemy1 = CreateCharacter("enemy1", CharacterTeam.Enemy);
        _actor.Abilities = new List<AbilityDataAsset> { _singleAbility, _singleAllyAbility, _allAbility };

        _battleMenuManager = new BattleMenuManager();
        _battleMenuManager.StartSelection(_actor, new List<CharacterStatus> { _actor, _ally, _enemy0, _enemy1 });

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

    // Left入力でFocusがAbilityからTargetへ切り替わる
    [Test]
    public void Left_TogglesFocus_FromAbilityToTarget()
    {
        Assert.AreEqual(BattleMenuFocus.Ability, _battleCursorSystem.Focus.CurrentValue, "初期状態がAbilityでないとこのテストの意味がないため");

        PressAndRelease(_keyboard.aKey);

        Assert.AreEqual(BattleMenuFocus.Target, _battleCursorSystem.Focus.CurrentValue);
    }

    // Right入力でFocusがTargetからAbilityへ切り替わる
    [Test]
    public void Right_TogglesFocus_FromTargetBackToAbility()
    {
        PressAndRelease(_keyboard.aKey); // Ability -> Target
        Assert.AreEqual(BattleMenuFocus.Target, _battleCursorSystem.Focus.CurrentValue, "事前条件としてTargetに切り替わっていないとこのテストの意味がないため");

        PressAndRelease(_keyboard.dKey);

        Assert.AreEqual(BattleMenuFocus.Ability, _battleCursorSystem.Focus.CurrentValue);
    }

    // Ability側カーソルが先頭(index0)のときUp入力してもカーソルは0のまま(下限クランプ)
    [Test]
    public void Up_AtAbilityListStart_AbilityCursorStaysAtZero()
    {
        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);

        PressAndRelease(_keyboard.wKey);

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // Down入力ごとにAbilityカーソルが1ずつ進む
    [Test]
    public void Down_MovesAbilityCursorForwardByOne()
    {
        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // Ability側カーソルが末尾(index2)を超えてDownしても末尾のままで先頭へは戻らない(上限クランプであり、ラップしない)
    [Test]
    public void Down_AtAbilityListEnd_AbilityCursorStaysAtMax_DoesNotWrapToZero()
    {
        PressAndRelease(_keyboard.sKey); // 0 -> 1
        PressAndRelease(_keyboard.sKey); // 1 -> 2 (末尾)
        Assert.AreEqual(2, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "事前条件として末尾に到達していないとこのテストの意味がないため");

        PressAndRelease(_keyboard.sKey); // 末尾を超えるDown

        Assert.AreEqual(2, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // Focus=TargetのときDown入力するとTargetカーソルが進み、Abilityカーソルは変化しない
    [Test]
    public void Down_MovesTargetCursor_WhenFocusIsTarget()
    {
        PressAndRelease(_keyboard.aKey); // Focus -> Target

        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(1, _battleCursorSystem.TargetCursorIndex.CurrentValue);
        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "Target側の移動でAbilityカーソルが動いてはいけない");
    }

    // Target側カーソルが末尾(index1)を超えてDownしても末尾のままで先頭へは戻らない(上限クランプであり、ラップしない)
    [Test]
    public void Down_AtTargetListEnd_TargetCursorStaysAtMax_DoesNotWrapToZero()
    {
        PressAndRelease(_keyboard.aKey); // Focus -> Target
        PressAndRelease(_keyboard.sKey); // 0 -> 1 (末尾)
        Assert.AreEqual(1, _battleCursorSystem.TargetCursorIndex.CurrentValue, "事前条件として末尾に到達していないとこのテストの意味がないため");

        PressAndRelease(_keyboard.sKey); // 末尾を超えるDown

        Assert.AreEqual(1, _battleCursorSystem.TargetCursorIndex.CurrentValue);
    }

    // Abilityカーソルを別のアビリティへ移動すると、BattleMenuManagerを介して対象リストが作り直され、Targetカーソルが0に戻る
    [Test]
    public void MovingAbilityCursor_RefreshesTargetList_AndResetsTargetCursorIndex()
    {
        PressAndRelease(_keyboard.aKey); // Focus -> Target
        PressAndRelease(_keyboard.sKey); // Targetカーソルを0->1に進める
        Assert.AreEqual(1, _battleCursorSystem.TargetCursorIndex.CurrentValue, "事前条件としてTargetカーソルが動いていないとこのテストの意味がないため");
        PressAndRelease(_keyboard.dKey); // Focus -> Ability

        PressAndRelease(_keyboard.sKey); // Abilityカーソルを0(Single)->1(SingleAlly)へ

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
        Assert.AreEqual(0, _battleCursorSystem.TargetCursorIndex.CurrentValue, "アビリティ切り替えでTargetカーソルは0にリセットされるべき");
        var targets = _battleMenuManager.TargetSelectElements.CurrentValue.Select(e => e.Target).ToList();
        Assert.AreEqual(2, targets.Count, "SingleAllyの対象(actorとally)2件に作り直されているべき");
        CollectionAssert.DoesNotContain(targets, _enemy0, "Single->SingleAllyへ切り替わったため敵は対象から除外されているべき");
    }

    // All(全体攻撃)のアビリティへAbilityカーソルを移動しても、対象範囲によらず単体ターゲットが必要なため対象リストは空にならない
    [Test]
    public void MovingAbilityCursor_ToAllAbility_TargetsAliveEnemies()
    {
        PressAndRelease(_keyboard.sKey); // 0(Single) -> 1(SingleAlly)
        PressAndRelease(_keyboard.sKey); // 1(SingleAlly) -> 2(All)

        var targets = _battleMenuManager.TargetSelectElements.CurrentValue.Select(e => e.Target).ToList();
        Assert.AreEqual(2, targets.Count, "Allも敵チーム(enemy0, enemy1)の2件が対象候補になるべき");
        CollectionAssert.Contains(targets, _enemy0);
        CollectionAssert.Contains(targets, _enemy1);
    }

    // Fire入力で現在のAbility/Targetカーソル位置がそのままBattleMenuManager.Confirmに渡される
    [Test]
    public void Fire_CallsConfirm_WithCurrentCursorIndices()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        PressAndRelease(_keyboard.aKey); // Focus -> Target
        PressAndRelease(_keyboard.sKey); // Target 0 -> 1 (ally)

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(_singleAllyAbility, confirmed.Value.Ability);
        Assert.AreSame(_ally, confirmed.Value.Target);
    }

    // StartSelectionの再実行でAbilitySelectElements/TargetSelectElementsが作り直され、両カーソルが0にリセットされる
    [Test]
    public void StartSelectionCalledAgain_ResetsBothCursorIndicesToZero()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        PressAndRelease(_keyboard.aKey); // Focus -> Target
        PressAndRelease(_keyboard.sKey); // Target 0 -> 1
        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "事前条件としてAbilityカーソルが動いていないとこのテストの意味がないため");
        Assert.AreEqual(1, _battleCursorSystem.TargetCursorIndex.CurrentValue, "事前条件としてTargetカーソルが動いていないとこのテストの意味がないため");

        _battleMenuManager.StartSelection(_actor, new List<CharacterStatus> { _actor, _ally, _enemy0, _enemy1 });

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
        Assert.AreEqual(0, _battleCursorSystem.TargetCursorIndex.CurrentValue);
    }

    void PressAndRelease(ButtonControl key)
    {
        Press(key);
        Release(key);
    }

    AbilityDataAsset CreateAbility(AbilityTarget target)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = target;
        _created.Add(ability);
        return ability;
    }

    static CharacterStatus CreateCharacter(string id, CharacterTeam team, bool isAlive = true)
    {
        var status = new CharacterStatus(id, id, null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
        if (!isAlive)
        {
            status.CurrentHp = 0;
        }
        return status;
    }
}
