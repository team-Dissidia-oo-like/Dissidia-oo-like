using System.Collections.Generic;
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

    // Left入力でFocusがAbilityからEnemyTargetへ切り替わる
    [Test]
    public void Left_TogglesFocus_FromAbilityToEnemyTarget()
    {
        Assert.AreEqual(BattleMenuFocus.Ability, _battleCursorSystem.Focus.CurrentValue, "初期状態がAbilityでないとこのテストの意味がないため");

        PressAndRelease(_keyboard.aKey);

        Assert.AreEqual(BattleMenuFocus.EnemyTarget, _battleCursorSystem.Focus.CurrentValue);
    }

    // Right入力でFocusがEnemyTargetからAbilityへ切り替わる
    [Test]
    public void Right_TogglesFocus_FromEnemyTargetBackToAbility()
    {
        PressAndRelease(_keyboard.aKey); // Ability -> EnemyTarget
        Assert.AreEqual(BattleMenuFocus.EnemyTarget, _battleCursorSystem.Focus.CurrentValue, "事前条件としてEnemyTargetに切り替わっていないとこのテストの意味がないため");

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

    // Focus=EnemyTargetのときDown入力するとEnemyTargetカーソルが進み、Abilityカーソルは変化しない
    [Test]
    public void Down_MovesEnemyTargetCursor_WhenFocusIsEnemyTarget()
    {
        PressAndRelease(_keyboard.aKey); // Focus -> EnemyTarget

        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "EnemyTarget側の移動でAbilityカーソルが動いてはいけない");
    }

    // EnemyTarget側カーソルが末尾(index1)を超えてDownしても末尾のままで先頭へは戻らない(上限クランプであり、ラップしない)
    [Test]
    public void Down_AtEnemyTargetListEnd_EnemyTargetCursorStaysAtMax_DoesNotWrapToZero()
    {
        PressAndRelease(_keyboard.aKey); // Focus -> EnemyTarget
        PressAndRelease(_keyboard.sKey); // 0 -> 1 (末尾。enemy0, enemy1の2件)
        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue, "事前条件として末尾に到達していないとこのテストの意味がないため");

        PressAndRelease(_keyboard.sKey); // 末尾を超えるDown

        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // Eキー入力でFocusの状態に関係なく敵ターゲットカーソルが直接進む(Ability側は変化しない)
    [Test]
    public void E_MovesEnemyTargetCursorForward_RegardlessOfFocus()
    {
        Assert.AreEqual(BattleMenuFocus.Ability, _battleCursorSystem.Focus.CurrentValue, "初期状態がAbilityでないとこのテストの意味がないため");

        PressAndRelease(_keyboard.eKey);

        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "Q/Eショートカットの移動でAbilityカーソルが動いてはいけない");
        Assert.AreEqual(BattleMenuFocus.Ability, _battleCursorSystem.Focus.CurrentValue, "Q/Eショートカットの操作でFocusが切り替わってはいけない");
    }

    // Qキー入力で敵ターゲットカーソルが戻る
    [Test]
    public void Q_MovesEnemyTargetCursorBackward()
    {
        PressAndRelease(_keyboard.eKey); // 0 -> 1

        PressAndRelease(_keyboard.qKey);

        Assert.AreEqual(0, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // Eキー入力で敵ターゲットカーソルが末尾(index1)を超えても末尾のままで先頭へは戻らない(上限クランプであり、ラップしない)
    [Test]
    public void E_AtEnemyTargetListEnd_EnemyTargetCursorStaysAtMax_DoesNotWrapToZero()
    {
        PressAndRelease(_keyboard.eKey); // 0 -> 1 (末尾。enemy0, enemy1の2件)
        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue, "事前条件として末尾に到達していないとこのテストの意味がないため");

        PressAndRelease(_keyboard.eKey); // 末尾を超えるE

        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // State B(味方選択中)ではQ/E入力を無視する(敵ターゲットカーソルは動かない)
    [Test]
    public void InAllySelectState_QE_DoesNotMoveEnemyTargetCursor()
    {
        PressAndRelease(_keyboard.sKey); // Ability -> SingleAlly
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移

        PressAndRelease(_keyboard.eKey);

        Assert.AreEqual(0, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
    }

    // Abilityカーソルを移動しても、敵ターゲット候補はアビリティに依存しないため作り直されない(同じ2件のまま)
    [Test]
    public void MovingAbilityCursor_DoesNotChangeEnemyTargetList()
    {
        var before = _battleMenuManager.EnemyTargetSelectElements.CurrentValue;

        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        PressAndRelease(_keyboard.sKey); // 1(SingleAlly) -> 2(All)

        Assert.AreSame(before, _battleMenuManager.EnemyTargetSelectElements.CurrentValue);
    }

    // Single指定のアビリティでFireすると、その場でOnSelectionConfirmedが発火する(State Bへは遷移しない)
    [Test]
    public void Fire_Single_FiresOnSelectionConfirmed_Immediately()
    {
        // Ability(Single, index0) / EnemyTarget(enemy1, index1)を選択
        PressAndRelease(_keyboard.aKey); // Focus -> EnemyTarget
        PressAndRelease(_keyboard.sKey); // EnemyTarget 0(enemy0) -> 1(enemy1)

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(_singleAbility, confirmed.Value.Ability);
        Assert.AreSame(_enemy1, confirmed.Value.EnemyTarget);
        Assert.IsNull(confirmed.Value.AllyTarget);
        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // SingleAlly指定のアビリティでFireすると、まだ確定せず味方選択(State B)へ遷移する
    [Test]
    public void Fire_SingleAlly_EntersAllySelectState_WithoutFiringYet()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsFalse(fired);
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // State B中はUp/DownでAllyTargetカーソルが動き、下限/上限でクランプされる(ラップしない)
    [Test]
    public void InAllySelectState_UpDown_MovesAllyCursor_Clamped()
    {
        PressAndRelease(_keyboard.sKey); // Ability -> SingleAlly
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移(AllyTarget候補は[actor(0), ally(1)]の2件)

        PressAndRelease(_keyboard.wKey); // 下限を超えるUp
        Assert.AreEqual(0, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue);

        PressAndRelease(_keyboard.sKey); // 0 -> 1
        Assert.AreEqual(1, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue);

        PressAndRelease(_keyboard.sKey); // 上限を超えるDown
        Assert.AreEqual(1, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue);
    }

    // State B中はLeft/Rightを入力してもFocusは切り替わらない(Ability/EnemyTargetの操作は凍結される)
    [Test]
    public void InAllySelectState_LeftRight_DoesNotToggleFocus()
    {
        PressAndRelease(_keyboard.sKey); // Ability -> SingleAlly
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移

        PressAndRelease(_keyboard.aKey);
        PressAndRelease(_keyboard.dKey);

        Assert.AreEqual(BattleMenuFocus.Ability, _battleCursorSystem.Focus.CurrentValue);
    }

    // State B中にFireすると、選択していた味方でOnSelectionConfirmedが発火する
    [Test]
    public void InAllySelectState_Fire_FiresOnSelectionConfirmed_WithChosenAlly()
    {
        PressAndRelease(_keyboard.sKey); // Ability -> SingleAlly
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移
        PressAndRelease(_keyboard.sKey); // AllyTarget 0(actor) -> 1(ally)

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(_singleAllyAbility, confirmed.Value.Ability);
        Assert.AreSame(_ally, confirmed.Value.AllyTarget);
        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // State B中にCancelすると、確定せずState Aへ戻る
    [Test]
    public void InAllySelectState_Cancel_ReturnsToStateA_WithoutFiring()
    {
        PressAndRelease(_keyboard.sKey); // Ability -> SingleAlly
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        PressAndRelease(_keyboard.escapeKey);

        Assert.IsFalse(fired);
        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // StartSelectionの再実行でAbility/EnemyTargetカーソルが0にリセットされる
    [Test]
    public void StartSelectionCalledAgain_ResetsCursorIndicesToZero()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0 -> 1
        PressAndRelease(_keyboard.aKey); // Focus -> EnemyTarget
        PressAndRelease(_keyboard.sKey); // EnemyTarget 0 -> 1
        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "事前条件としてAbilityカーソルが動いていないとこのテストの意味がないため");
        Assert.AreEqual(1, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue, "事前条件としてEnemyTargetカーソルが動いていないとこのテストの意味がないため");

        _battleMenuManager.StartSelection(_actor, new List<CharacterStatus> { _actor, _ally, _enemy0, _enemy1 });

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
        Assert.AreEqual(0, _battleCursorSystem.EnemyTargetCursorIndex.CurrentValue);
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
            status.SetCurrentHp(0);
        }
        return status;
    }
}
