using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// BattleCursorSystem.OnCursorMoved / OnEnemyTargetShortcut を検証する。根拠: ticket-416 実装方針「Modelに足す通知」
[TestFixture]
public class BattleCursorSystem_SoundNotification_Test : InputTestFixture
{
    Keyboard _keyboard;
    List<Object> _created;

    CharacterStatus _actor;
    CharacterStatus _ally;
    CharacterStatus _enemy0;
    CharacterStatus _enemy1;

    BattleInput _battleInput;
    BattleMenuManager _battleMenuManager;
    BattleCursorSystem _battleCursorSystem;

    int _moved;
    int _shortcut;
    CompositeDisposable _subscriptions;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _created = new List<Object>();

        _actor = CreateCharacter("actor", CharacterTeam.Player);
        _ally = CreateCharacter("ally", CharacterTeam.Player);
        _enemy0 = CreateCharacter("enemy0", CharacterTeam.Enemy);
        _enemy1 = CreateCharacter("enemy1", CharacterTeam.Enemy);
        // index0=Single, index1=SingleAlly
        _actor.Abilities = new List<AbilityDataAsset> { CreateAbility(AbilityTarget.Single), CreateAbility(AbilityTarget.SingleAlly) };

        _battleMenuManager = new BattleMenuManager();
        StartSelection(_actor, _ally, _enemy0, _enemy1);

        _battleInput = new BattleInput();
        _battleCursorSystem = new BattleCursorSystem(_battleInput, _battleMenuManager);

        _moved = 0;
        _shortcut = 0;
        _subscriptions = new CompositeDisposable();
        _battleCursorSystem.OnCursorMoved.Subscribe(_ => _moved++).AddTo(_subscriptions);
        _battleCursorSystem.OnEnemyTargetShortcut.Subscribe(_ => _shortcut++).AddTo(_subscriptions);
    }

    public override void TearDown()
    {
        _subscriptions?.Dispose();
        _battleInput?.Dispose();
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        base.TearDown();
    }

    // ---- OnCursorMoved ----

    // アビリティカーソルが動くと1回だけ流れる(キーを離しても増えない)
    [Test]
    public void アビリティカーソルが動くとOnCursorMovedが1回流れる()
    {
        Tap(_keyboard.sKey);

        Assert.AreEqual(1, _moved);
    }

    // 動くたびに1回ずつ流れる
    [Test]
    public void 動くたびにOnCursorMovedが1回ずつ流れる()
    {
        Tap(_keyboard.sKey);
        Tap(_keyboard.wKey);

        Assert.AreEqual(2, _moved);
    }

    // アビリティの先頭で上を押しても流れない
    [Test]
    public void アビリティの先頭で上を押してもOnCursorMovedは流れない()
    {
        Tap(_keyboard.wKey);

        Assert.AreEqual(0, _moved);
    }

    // アビリティの末尾で下を押しても流れない
    [Test]
    public void アビリティの末尾で下を押してもOnCursorMovedは流れない()
    {
        Tap(_keyboard.sKey);
        _moved = 0;

        Tap(_keyboard.sKey);

        Assert.AreEqual(0, _moved);
    }

    // アビリティ一覧が空のときは、上下を押しても流れない
    [Test]
    public void アビリティ一覧が空ならOnCursorMovedは流れない()
    {
        ClearAbilities();

        Tap(_keyboard.sKey);
        Tap(_keyboard.wKey);

        Assert.AreEqual(0, _moved);
    }

    // 下を押したまま左を押しても、カーソルは動かないので増えない
    [Test]
    public void 下を押したまま左を押してもOnCursorMovedは増えない()
    {
        Press(_keyboard.sKey);
        Press(_keyboard.aKey);

        Assert.AreEqual(1, _moved);
    }

    // 左右だけでは流れない
    [Test]
    public void 左右だけではOnCursorMovedは流れない()
    {
        Tap(_keyboard.aKey);
        Tap(_keyboard.dKey);

        Assert.AreEqual(0, _moved);
    }

    // Q/Eで敵ターゲットカーソルが動いても流れない
    [Test]
    public void QとEではOnCursorMovedは流れない()
    {
        Tap(_keyboard.eKey);
        Tap(_keyboard.qKey);

        Assert.AreEqual(0, _moved);
    }

    // 確認画面の表示中に上下を押しても流れない
    [Test]
    public void 確認画面の表示中はOnCursorMovedが流れない()
    {
        Press(_keyboard.dKey);

        Tap(_keyboard.sKey);

        Assert.AreEqual(0, _moved);
    }

    // 次の手番で一覧が更新されてカーソルが先頭へ戻っても流れない
    [Test]
    public void 一覧の更新で先頭へ戻ってもOnCursorMovedは流れない()
    {
        Tap(_keyboard.sKey);
        _moved = 0;

        StartSelection(_actor, _ally, _enemy0, _enemy1);

        Assert.AreEqual(0, _battleCursorSystem.AbilityCursorIndex.CurrentValue, "前提: 先頭へ戻っていること");
        Assert.AreEqual(0, _moved);
    }

    // 味方ターゲットカーソルが動くと1回流れる
    [Test]
    public void 味方ターゲットカーソルが動くとOnCursorMovedが1回流れる()
    {
        EnterAllySelect();

        Tap(_keyboard.sKey);

        Assert.AreEqual(1, _moved);
    }

    // 味方ターゲットの先頭で上を押しても流れない
    [Test]
    public void 味方ターゲットの先頭で上を押してもOnCursorMovedは流れない()
    {
        EnterAllySelect();

        Tap(_keyboard.wKey);

        Assert.AreEqual(0, _moved);
    }

    // 味方ターゲットの末尾で下を押しても流れない
    [Test]
    public void 味方ターゲットの末尾で下を押してもOnCursorMovedは流れない()
    {
        EnterAllySelect();
        Tap(_keyboard.sKey);
        _moved = 0;

        Tap(_keyboard.sKey);

        Assert.AreEqual(0, _moved);
    }

    // 味方選択をやめて入り直し、味方ターゲットカーソルが先頭へ戻っても流れない
    [Test]
    public void 味方選択に入り直して先頭へ戻ってもOnCursorMovedは流れない()
    {
        EnterAllySelect();
        Tap(_keyboard.sKey);
        Tap(_keyboard.escapeKey);
        _moved = 0;

        Tap(_keyboard.enterKey);

        Assert.AreEqual(0, _battleCursorSystem.AllyTargetCursorIndex.CurrentValue, "前提: 先頭へ戻っていること");
        Assert.AreEqual(0, _moved);
    }

    // ---- OnEnemyTargetShortcut ----

    // Eを押すと1回流れる
    [Test]
    public void EでOnEnemyTargetShortcutが1回流れる()
    {
        Tap(_keyboard.eKey);

        Assert.AreEqual(1, _shortcut);
    }

    // Qを押すと、先頭で動かなくても1回流れる
    [Test]
    public void 先頭でQを押してもOnEnemyTargetShortcutが1回流れる()
    {
        Tap(_keyboard.qKey);

        Assert.AreEqual(1, _shortcut);
    }

    // 敵ターゲットが1体で動かなくても流れる
    [Test]
    public void 敵が1体でもOnEnemyTargetShortcutが流れる()
    {
        StartSelection(_actor, _ally, _enemy0);

        Tap(_keyboard.qKey);
        Tap(_keyboard.eKey);

        Assert.AreEqual(2, _shortcut);
    }

    // 味方選択中もアビリティ一覧は残っているので、Q/Eで流れる
    [Test]
    public void 味方選択中もOnEnemyTargetShortcutが流れる()
    {
        EnterAllySelect();

        Tap(_keyboard.eKey);

        Assert.AreEqual(1, _shortcut);
    }

    // アビリティ一覧が空なら、Q/Eを押しても流れない
    [Test]
    public void アビリティ一覧が空ならOnEnemyTargetShortcutは流れない()
    {
        ClearAbilities();

        Tap(_keyboard.qKey);
        Tap(_keyboard.eKey);

        Assert.AreEqual(0, _shortcut);
    }

    // アビリティの確定で一覧が消えた後は、Q/Eを押しても流れない
    [Test]
    public void 確定後はOnEnemyTargetShortcutが流れない()
    {
        Tap(_keyboard.enterKey);
        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "前提: 一覧が消えていること");

        Tap(_keyboard.eKey);

        Assert.AreEqual(0, _shortcut);
    }

    // 確認画面の表示中は、Q/Eを押しても流れない
    [Test]
    public void 確認画面の表示中はOnEnemyTargetShortcutが流れない()
    {
        Press(_keyboard.dKey);

        Tap(_keyboard.qKey);
        Tap(_keyboard.eKey);

        Assert.AreEqual(0, _shortcut);
    }

    // 上下のカーソル移動ではOnEnemyTargetShortcutは流れない
    [Test]
    public void 上下ではOnEnemyTargetShortcutは流れない()
    {
        Tap(_keyboard.sKey);

        Assert.AreEqual(0, _shortcut);
    }

    // 一覧の更新で敵ターゲットカーソルが先頭へ戻っても、OnEnemyTargetShortcutは流れない
    [Test]
    public void 一覧の更新ではOnEnemyTargetShortcutは流れない()
    {
        Tap(_keyboard.eKey);
        _shortcut = 0;

        StartSelection(_actor, _ally, _enemy0, _enemy1);

        Assert.AreEqual(0, _shortcut);
    }

    // SingleAllyのアビリティを確定して味方選択に入り、通知の数を数え直す
    void EnterAllySelect()
    {
        Tap(_keyboard.sKey);
        Tap(_keyboard.enterKey);
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "前提: 味方選択に入っていること");
        _moved = 0;
        _shortcut = 0;
    }

    void ClearAbilities()
    {
        _actor.Abilities = new List<AbilityDataAsset>();
        StartSelection(_actor, _ally, _enemy0, _enemy1);
    }

    void StartSelection(CharacterStatus actor, params CharacterStatus[] others) =>
        _battleMenuManager.StartSelection(actor, new[] { actor }.Concat(others).ToList());

    void Tap(ButtonControl key)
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

    static CharacterStatus CreateCharacter(string id, CharacterTeam team) =>
        new CharacterStatus(id, id, null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
}
