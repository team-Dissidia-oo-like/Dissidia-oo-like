using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

// BattleMenu_ViewModel.IsShowingAbilityDetailが、BattleCursorSystem.IsShowingAbilityDetailをそのままViewへ中継することを検証する(ticket-262)。
[TestFixture]
public class BattleMenu_ViewModel_Test : InputTestFixture
{
    Keyboard _keyboard;
    List<Object> _created;

    BattleInput _battleInput;
    BattleMenuManager _battleMenuManager;
    BattleCursorSystem _battleCursorSystem;
    BattleMenu_ViewModel _viewModel;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _created = new List<Object>();

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);

        var actor = new CharacterStatus("actor", "actor", null, CharacterTeam.Player, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
        var enemy = new CharacterStatus("enemy", "enemy", null, CharacterTeam.Enemy, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
        actor.Abilities = new List<AbilityDataAsset> { ability };

        _battleMenuManager = new BattleMenuManager();
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        _battleInput = new BattleInput();
        _battleCursorSystem = new BattleCursorSystem(_battleInput, _battleMenuManager);
        _viewModel = new BattleMenu_ViewModel(_battleMenuManager, _battleCursorSystem);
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

    // 構築直後のIsShowingAbilityDetailは、BattleCursorSystem側の初期値(false)と一致する
    [Test]
    public void 構築直後_IsShowingAbilityDetailはfalse()
    {
        Assert.IsFalse(_viewModel.IsShowingAbilityDetail.CurrentValue);
    }

    // BattleCursorSystem側がtrueになると(State Aで一覧があるときにAを押す)、ViewModel側もtrueになる
    [Test]
    public void CursorSystem側がtrueになるとViewModel側もtrueになる()
    {
        Press(_keyboard.aKey);
        Assert.IsTrue(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue, "事前条件としてBattleCursorSystem側がtrueになっていないとこのテストの意味がないため");

        Assert.IsTrue(_viewModel.IsShowingAbilityDetail.CurrentValue);
    }

    // BattleCursorSystem側がtrueからfalseに戻ると(Aを離す)、ViewModel側もfalseに戻る
    [Test]
    public void CursorSystem側がfalseに戻るとViewModel側もfalseに戻る()
    {
        Press(_keyboard.aKey);

        Release(_keyboard.aKey);
        Assert.IsFalse(_battleCursorSystem.IsShowingAbilityDetail.CurrentValue, "事前条件としてBattleCursorSystem側がfalseに戻っていないとこのテストの意味がないため");

        Assert.IsFalse(_viewModel.IsShowingAbilityDetail.CurrentValue);
    }
}
