using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// BattleCursorSystemの上下移動が「上下方向の入力(上/下/なし)が前回から変化し、かつ変化後が上または下のとき」だけ
// 1つ動くことを検証する(ticket-262)。Wを押したままA/Dを押す・離すだけではカーソルが動かないこと。
// State Aのアビリティカーソル・State Bの味方カーソルの両方が対象。
[TestFixture]
public class BattleCursorSystem_VerticalMoveEdge_Test : InputTestFixture
{
    Keyboard _keyboard;
    List<Object> _created;

    CharacterStatus _actor;
    CharacterStatus _ally0;
    CharacterStatus _ally1;
    CharacterStatus _enemy0;

    BattleInput _battleInput;
    BattleMenuManager _battleMenuManager;
    BattleCursorSystem _battleCursorSystem;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _created = new List<Object>();

        _actor = CreateCharacter("actor", CharacterTeam.Player);
        _ally0 = CreateCharacter("ally0", CharacterTeam.Player);
        _ally1 = CreateCharacter("ally1", CharacterTeam.Player);
        _enemy0 = CreateCharacter("enemy0", CharacterTeam.Enemy);

        // Ability構成: index0=Single, index1=SingleAlly, index2=All, index3=Single
        // (末尾クランプに当たって「余計に動いた」ことが見えなくならないよう、4件用意する)
        _actor.Abilities = new List<AbilityDataAsset>
        {
            CreateAbility(AbilityTarget.Single),
            CreateAbility(AbilityTarget.SingleAlly),
            CreateAbility(AbilityTarget.All),
            CreateAbility(AbilityTarget.Single),
        };

        _battleMenuManager = new BattleMenuManager();
        // 味方候補は[actor(0), ally0(1), ally1(2)]の3件(State Bで「余計に動いた」ことが見えるよう3件用意する)
        _battleMenuManager.StartSelection(_actor, new List<CharacterStatus> { _actor, _ally0, _ally1, _enemy0 });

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

    // State AでSを押したままAを押しても、上下入力は変化していないためアビリティカーソルは動かない
    [Test]
    public void StateA_Sを押したままAを押してもアビリティカーソルは動かない()
    {
        Press(_keyboard.sKey); // 0 -> 1
        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "事前条件としてSを押した時点で1つ動いていないとこのテストの意味がないため");

        Press(_keyboard.aKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでSを押したままAを押して離しても、上下入力は変化していないためアビリティカーソルは動かない
    [Test]
    public void StateA_Sを押したままAを押して離してもアビリティカーソルは動かない()
    {
        Press(_keyboard.sKey); // 0 -> 1
        Press(_keyboard.aKey);

        Release(_keyboard.aKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでWを押したままAを押して離しても、上下入力は変化していないためアビリティカーソルは動かない
    [Test]
    public void StateA_Wを押したままAを押して離してもアビリティカーソルは動かない()
    {
        PressAndRelease(_keyboard.sKey); // 0 -> 1
        PressAndRelease(_keyboard.sKey); // 1 -> 2
        Press(_keyboard.wKey); // 2 -> 1
        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "事前条件としてWを押した時点で1つ上に動いていないとこのテストの意味がないため");

        Press(_keyboard.aKey);
        Release(_keyboard.aKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでSを押したままDを押して離しても、上下入力は変化していないためアビリティカーソルは動かない
    [Test]
    public void StateA_Sを押したままDを押して離してもアビリティカーソルは動かない()
    {
        Press(_keyboard.sKey); // 0 -> 1
        Press(_keyboard.dKey);

        Release(_keyboard.dKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでAを押したままSを押すと、上下入力が「なし→下」に変化したためアビリティカーソルが1つ動く
    [Test]
    public void StateA_Aを押したままSを押すとアビリティカーソルが1つ動く()
    {
        Press(_keyboard.aKey);

        Press(_keyboard.sKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでAを押したままWを押すと、上下入力が「なし→上」に変化したためアビリティカーソルが上に1つ動く
    [Test]
    public void StateA_Aを押したままWを押すとアビリティカーソルが上に1つ動く()
    {
        PressAndRelease(_keyboard.sKey); // 0 -> 1
        Press(_keyboard.aKey);

        Press(_keyboard.wKey);

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでSを押して離すを繰り返すと、押すたびに1つずつ動く(従来通り)
    [Test]
    public void StateA_Sを押して離すを繰り返すと押すたびに1つずつ動く()
    {
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(3, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでSを押したまま離すだけ(下→なし)では、変化後が上でも下でもないためアビリティカーソルは戻らない
    [Test]
    public void StateA_Sを離すだけではアビリティカーソルは動かない()
    {
        Press(_keyboard.sKey); // 0 -> 1

        Release(_keyboard.sKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでSを押したままWを押すと、WSの合成で上下入力が「なし」になるためアビリティカーソルは動かない
    [Test]
    public void StateA_Sを押したままWを押すと上下が打ち消し合いアビリティカーソルは動かない()
    {
        Press(_keyboard.sKey); // 0 -> 1

        Press(_keyboard.wKey);

        Assert.AreEqual(1, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State AでSとWの同時押しからSを離すと、上下入力が「なし→上」に変化したためアビリティカーソルが上に1つ動く
    [Test]
    public void StateA_SとWの同時押しからSを離すとアビリティカーソルが上に1つ動く()
    {
        Press(_keyboard.sKey); // 0 -> 1
        Press(_keyboard.wKey); // 打ち消し合い(なし)

        Release(_keyboard.sKey);

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue);
    }

    // State BでSを押したままAを押して離しても、上下入力は変化していないため味方カーソルは動かない
    [Test]
    public void StateB_Sを押したままAを押して離しても味方カーソルは動かない()
    {
        EnterAllySelectState();
        Press(_keyboard.sKey); // 味方 0 -> 1
        Assert.AreEqual(1, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue, "事前条件としてSを押した時点で1つ動いていないとこのテストの意味がないため");

        Press(_keyboard.aKey);
        Release(_keyboard.aKey);

        Assert.AreEqual(1, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue);
    }

    // State BでSを押したままDを押して離しても、上下入力は変化していないため味方カーソルは動かない
    [Test]
    public void StateB_Sを押したままDを押して離しても味方カーソルは動かない()
    {
        EnterAllySelectState();
        Press(_keyboard.sKey); // 味方 0 -> 1

        Press(_keyboard.dKey);
        Release(_keyboard.dKey);

        Assert.AreEqual(1, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue);
    }

    // State BでAを押したままSを押すと、上下入力が「なし→下」に変化したため味方カーソルが1つ動く
    [Test]
    public void StateB_Aを押したままSを押すと味方カーソルが1つ動く()
    {
        EnterAllySelectState();
        Press(_keyboard.aKey);

        Press(_keyboard.sKey);

        Assert.AreEqual(1, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue);
    }

    // State BでSを押して離すを繰り返すと、押すたびに1つずつ動く(従来通り)
    [Test]
    public void StateB_Sを押して離すを繰り返すと押すたびに1つずつ動く()
    {
        EnterAllySelectState();

        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(2, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue);
    }

    void EnterAllySelectState()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "事前条件としてState Bへ遷移していないとこのテストの意味がないため");
        Assert.AreEqual(0, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue, "事前条件として味方カーソルが先頭にいないとこのテストの意味がないため");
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

    static CharacterStatus CreateCharacter(string id, CharacterTeam team)
    {
        return new CharacterStatus(id, id, null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
    }
}
