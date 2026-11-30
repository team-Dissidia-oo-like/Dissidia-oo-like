using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// StatusInspectCursorSystem.OnConfirmed を検証する。根拠: ticket-416 実装方針「Modelに足す通知」
[TestFixture]
public class StatusInspectCursorSystem_SoundNotification_Test : InputTestFixture
{
    Keyboard _keyboard;
    List<Object> _created;
    CharacterStatus _ally;
    StatusEffectManager _statusEffectManager;
    BattleInput _battleInput;
    StatusInspectCursorSystem _system;

    int _confirmed;
    CompositeDisposable _subscriptions;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _created = new List<Object>();

        // 味方1体・敵1体なので、確認画面を開いた直後は2行
        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(CreateCharacterData<PlayerDataAsset>("味方"), 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(CreateCharacterData<EnemyDataAsset>("敵"), 0) });
        var memberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(memberManager, new TurnOrderCalculator());
        _statusEffectManager = new StatusEffectManager(turnManager, memberManager);
        _ally = memberManager.Characters.Single(c => c.Team == CharacterTeam.Player);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        _ally.Abilities = new List<AbilityDataAsset> { ability };

        var menuManager = new BattleMenuManager();
        menuManager.StartSelection(_ally, memberManager.Characters);
        _battleInput = new BattleInput();
        var cursorSystem = new BattleCursorSystem(_battleInput, menuManager);
        _system = new StatusInspectCursorSystem(_battleInput, cursorSystem, memberManager, _statusEffectManager);

        _confirmed = 0;
        _subscriptions = new CompositeDisposable();
        _system.OnConfirmed.Subscribe(_ => _confirmed++).AddTo(_subscriptions);
    }

    public override void TearDown()
    {
        _subscriptions?.Dispose();
        _battleInput?.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        base.TearDown();
    }

    // ---- OnConfirmed ----

    // キャラの行を開くと1回流れる
    [Test]
    public void キャラの行を開くとOnConfirmedが1回流れる()
    {
        Press(_keyboard.dKey);

        Tap(_keyboard.enterKey);

        Assert.AreEqual(1, _confirmed);
    }

    // キャラの行を閉じても1回流れる
    [Test]
    public void キャラの行を閉じるとOnConfirmedが1回流れる()
    {
        Press(_keyboard.dKey);
        Tap(_keyboard.enterKey);
        _confirmed = 0;

        Tap(_keyboard.enterKey);

        Assert.AreEqual(1, _confirmed);
    }

    // 効果の行を開閉すると、それぞれ1回流れる
    [Test]
    public void 効果の行の開閉でOnConfirmedが1回ずつ流れる()
    {
        ApplyBuffToAlly();
        Press(_keyboard.dKey);
        Tap(_keyboard.enterKey);
        Tap(_keyboard.sKey);
        Assert.IsFalse(CurrentRow().IsCharacter, "前提: 効果の行にいること");
        _confirmed = 0;

        Tap(_keyboard.enterKey);
        Tap(_keyboard.enterKey);

        Assert.AreEqual(2, _confirmed);
    }

    // 特殊パラメータの行を開閉すると、それぞれ1回流れる
    [Test]
    public void 特殊パラメータの行の開閉でOnConfirmedが1回ずつ流れる()
    {
        var parameter = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        _created.Add(parameter);
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { parameter };
        Press(_keyboard.dKey);
        Tap(_keyboard.enterKey);
        Tap(_keyboard.sKey);
        Assert.IsTrue(CurrentRow().IsSpecialParameter, "前提: 特殊パラメータの行にいること");
        _confirmed = 0;

        Tap(_keyboard.enterKey);
        Tap(_keyboard.enterKey);

        Assert.AreEqual(2, _confirmed);
    }

    // 確認中でなければ、Enterを押しても流れない
    [Test]
    public void 確認中でなければOnConfirmedは流れない()
    {
        Tap(_keyboard.enterKey);

        Assert.AreEqual(0, _confirmed);
    }

    // 確認画面を開いて閉じるだけでは流れない
    [Test]
    public void 開いて閉じるだけではOnConfirmedは流れない()
    {
        Tap(_keyboard.dKey);

        Assert.AreEqual(0, _confirmed);
    }

    // カーソル移動では流れない
    [Test]
    public void カーソル移動ではOnConfirmedは流れない()
    {
        Press(_keyboard.dKey);

        Tap(_keyboard.sKey);

        Assert.AreEqual(0, _confirmed);
    }

    StatusInspectRow CurrentRow() => _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue];

    void ApplyBuffToAlly()
    {
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = "バフ";
        buff.DurationTurns = 3;
        buff.Frame = EffectFrame.Silver;
        _created.Add(buff);
        Assert.IsTrue(_statusEffectManager.TryApply(_ally.Id, buff), "前提: 効果が付与できること");
    }

    void Tap(ButtonControl key)
    {
        Press(key);
        Release(key);
    }

    // OnValidateはCreateInstanceでは実行されずIdが空のままになるため、明示的に呼び出す
    T CreateCharacterData<T>(string name) where T : CharacterDataAsset
    {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.Name = name;
        asset.Speed = 10f;
        asset.HP = 100;
        typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(asset, null);
        _created.Add(asset);
        return asset;
    }
}
