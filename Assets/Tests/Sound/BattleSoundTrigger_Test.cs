using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NSubstitute;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;

// BattleSoundTrigger(戦闘画面の通知をBGM・SEに変える)を検証する。根拠: ticket-416 実装方針「通知を音に変えるクラス」
[TestFixture]
public class BattleSoundTrigger_Test : InputTestFixture
{
    Keyboard _keyboard;
    List<Object> _created;
    float _timeScale;

    CharacterStatus _ally0;
    CharacterStatus _ally1;
    CharacterStatus _enemy0;
    CharacterStatus _enemy1;

    BattleMemberManager _memberManager;
    BattleInput _battleInput;
    BattleMenuManager _menuManager;
    BattleCursorSystem _cursorSystem;
    StatusInspectCursorSystem _inspectCursorSystem;
    BattlePauseState _pauseState;
    BattlePauseMenuManager _pauseMenuManager;
    BattleResultState _resultState;
    BattleResultManager _resultManager;
    AbilityMotionState _motionState;
    ISoundPlayer _soundPlayer;
    BattleSoundTrigger _trigger;

    public override void Setup()
    {
        base.Setup();
        _timeScale = Time.timeScale; // Pause/Resumeが書き換えるため、終わったら戻す
        _keyboard = InputSystem.AddDevice<Keyboard>();
        _created = new List<Object>();

        var setupData = new BattleSetupData();
        setupData.Set(
            new List<PlayerDataPositionPair>
            {
                new PlayerDataPositionPair(CreateCharacterData<PlayerDataAsset>("味方0"), 0),
                new PlayerDataPositionPair(CreateCharacterData<PlayerDataAsset>("味方1"), 1),
            },
            new List<EnemyDataPositionPair>
            {
                new EnemyDataPositionPair(CreateCharacterData<EnemyDataAsset>("敵0"), 0),
                new EnemyDataPositionPair(CreateCharacterData<EnemyDataAsset>("敵1"), 1),
            });
        _memberManager = new BattleMemberManager(setupData);
        var players = _memberManager.Characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        var enemies = _memberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        _ally0 = players[0];
        _ally1 = players[1];
        _enemy0 = enemies[0];
        _enemy1 = enemies[1];
        // index0=Single, index1=SingleAlly
        _ally0.Abilities = new List<AbilityDataAsset> { CreateAbility(AbilityTarget.Single), CreateAbility(AbilityTarget.SingleAlly) };

        var turnManager = new TurnManager(_memberManager, new TurnOrderCalculator());
        _menuManager = new BattleMenuManager();
        _menuManager.StartSelection(_ally0, _memberManager.Characters);
        _battleInput = new BattleInput();
        _cursorSystem = new BattleCursorSystem(_battleInput, _menuManager);
        _inspectCursorSystem = new StatusInspectCursorSystem(_battleInput, _cursorSystem, _memberManager, new StatusEffectManager(turnManager, _memberManager));
        _pauseState = new BattlePauseState(_battleInput);
        _pauseMenuManager = new BattlePauseMenuManager(_pauseState, new BattleRetireService());
        _resultState = new BattleResultState();
        _resultManager = new BattleResultManager(_battleInput, _resultState, new BattleResultService());
        _motionState = new AbilityMotionState();

        _soundPlayer = Substitute.For<ISoundPlayer>();
        _trigger = CreateTrigger(_soundPlayer);
    }

    public override void TearDown()
    {
        LogAssert.ignoreFailingMessages = false;
        _trigger?.Dispose();
        _battleInput?.Dispose();
        Time.timeScale = _timeScale;
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        base.TearDown();
    }

    // ---- 構築時 ----

    // 構築時に戦闘のBGMを1回だけ鳴らす
    [Test]
    public void 構築時にBattleのBGMを鳴らす()
    {
        _soundPlayer.Received(1).PlayBgm(BgmId.Battle);
        _soundPlayer.Received(1).PlayBgm(Arg.Any<BgmId>());
    }

    // 構築しただけではSEを鳴らさない
    [Test]
    public void 構築しただけではSEを鳴らさない()
    {
        AssertNoSe();
    }

    // 操作してもBGMを鳴らし直さない
    [Test]
    public void 操作してもBGMを鳴らし直さない()
    {
        Tap(_keyboard.sKey);
        Tap(_keyboard.enterKey);

        _soundPlayer.Received(1).PlayBgm(Arg.Any<BgmId>());
    }

    // 確認画面の表示中に構築しても、構築しただけではSEを鳴らさない
    [Test]
    public void 確認画面の表示中に構築してもSEを鳴らさない()
    {
        Press(_keyboard.dKey);
        Assert.IsTrue(_cursorSystem.IsInspectingStatus.CurrentValue, "前提: 確認画面の表示中であること");
        var player = Substitute.For<ISoundPlayer>();

        using var trigger = CreateTrigger(player);

        player.DidNotReceive().PlaySe(Arg.Any<SeId>());
    }

    // ポーズ中に構築しても、構築しただけではSEを鳴らさない
    [Test]
    public void ポーズ中に構築してもSEを鳴らさない()
    {
        _pauseState.Pause();
        var player = Substitute.For<ISoundPlayer>();

        using var trigger = CreateTrigger(player);

        player.DidNotReceive().PlaySe(Arg.Any<SeId>());
    }

    // ---- アビリティ選択 ----

    // アビリティカーソルが動くと、CursorMoveだけを1回鳴らす
    [Test]
    public void アビリティカーソルが動くとCursorMoveを鳴らす()
    {
        Tap(_keyboard.sKey);

        AssertOnlySe(SeId.CursorMove);
    }

    // カーソルが端で動かなければ鳴らさない
    [Test]
    public void カーソルが動かなければ鳴らさない()
    {
        Tap(_keyboard.wKey);

        AssertNoSe();
    }

    // 味方ターゲットカーソルが動くと、CursorMoveだけを1回鳴らす
    [Test]
    public void 味方ターゲットカーソルが動くとCursorMoveを鳴らす()
    {
        EnterAllySelect();

        Tap(_keyboard.sKey);

        AssertOnlySe(SeId.CursorMove);
    }

    // アビリティを確定すると、Confirmだけを1回鳴らす
    [Test]
    public void アビリティの確定でConfirmを鳴らす()
    {
        Tap(_keyboard.enterKey);

        AssertOnlySe(SeId.Confirm);
    }

    // 味方選択へ遷移すると、Confirmだけを1回鳴らす
    [Test]
    public void 味方選択への遷移でConfirmを鳴らす()
    {
        Tap(_keyboard.sKey);
        _soundPlayer.ClearReceivedCalls();

        Tap(_keyboard.enterKey);

        AssertOnlySe(SeId.Confirm);
    }

    // 味方を確定すると、Confirmだけを1回鳴らす(Cancelは鳴らさない)
    [Test]
    public void 味方の確定でConfirmを鳴らす()
    {
        EnterAllySelect();

        Tap(_keyboard.enterKey);

        AssertOnlySe(SeId.Confirm);
    }

    // 味方選択をEscでやめると、Cancelだけを1回鳴らす
    [Test]
    public void 味方選択をやめるとCancelを鳴らす()
    {
        EnterAllySelect();

        Tap(_keyboard.escapeKey);

        AssertOnlySe(SeId.Cancel);
    }

    // Q/Eを押すと、動くかどうかによらずConfirmだけを1回鳴らす
    [TestCase(Key.Q)]
    [TestCase(Key.E)]
    public void QとEでConfirmを鳴らす(Key key)
    {
        Tap(_keyboard[key]);

        AssertOnlySe(SeId.Confirm);
    }

    // アビリティ一覧が空のときは、D・Q・Eのどれを押しても鳴らさない
    [TestCase(Key.D)]
    [TestCase(Key.Q)]
    [TestCase(Key.E)]
    public void アビリティ一覧が空なら鳴らさない(Key key)
    {
        ClearAbilities();

        Tap(_keyboard[key]);

        AssertNoSe();
    }

    // ---- 確認画面 ----

    // Dを押して確認画面を開くと、Confirmだけを1回鳴らす
    [Test]
    public void 確認画面を開くとConfirmを鳴らす()
    {
        Press(_keyboard.dKey);

        AssertOnlySe(SeId.Confirm);
    }

    // Dを離して確認画面を閉じても鳴らさない
    [Test]
    public void 確認画面を閉じても鳴らさない()
    {
        OpenInspect();

        Release(_keyboard.dKey);

        AssertNoSe();
    }

    // 確認画面を開き直すと、再びConfirmを1回鳴らす
    [Test]
    public void 確認画面を開き直すと再びConfirmを鳴らす()
    {
        Tap(_keyboard.dKey);
        _soundPlayer.ClearReceivedCalls();

        Tap(_keyboard.dKey);

        AssertOnlySe(SeId.Confirm);
    }

    // 確認画面のカーソルが動くと、CursorMoveだけを1回鳴らす
    [Test]
    public void 確認画面のカーソルが動くとCursorMoveを鳴らす()
    {
        OpenInspect();

        Tap(_keyboard.sKey);

        AssertOnlySe(SeId.CursorMove);
    }

    // 確認画面で行を開くと、Confirmだけを1回鳴らす
    [Test]
    public void 確認画面で行を開くとConfirmを鳴らす()
    {
        OpenInspect();

        Tap(_keyboard.enterKey);

        AssertOnlySe(SeId.Confirm);
    }

    // ---- ポーズ ----

    // ポーズを開くと、Cancelだけを1回鳴らす
    [Test]
    public void ポーズを開くとCancelを鳴らす()
    {
        _pauseState.Pause();

        AssertOnlySe(SeId.Cancel);
    }

    // IsPausedがfalseに戻ったこと自体では鳴らさない
    [Test]
    public void ポーズが終わっても鳴らさない()
    {
        OpenPause();

        _pauseState.Resume();

        AssertNoSe();
    }

    // ポーズメニューのカーソルが動くと、CursorMoveだけを1回鳴らす
    [Test]
    public void ポーズメニューのカーソルが動くとCursorMoveを鳴らす()
    {
        OpenPause();

        _pauseMenuManager.MoveCursor(1);

        AssertOnlySe(SeId.CursorMove);
    }

    // ポーズメニューの確定で、Confirmだけを1回鳴らす
    [Test]
    public void ポーズメニューの確定でConfirmを鳴らす()
    {
        OpenPause();

        _pauseMenuManager.Confirm();

        AssertOnlySe(SeId.Confirm);
    }

    // ポーズメニューのCancelで、Cancelだけを1回鳴らす
    [Test]
    public void ポーズメニューのCancelでCancelを鳴らす()
    {
        OpenPause();

        _pauseMenuManager.Cancel();

        AssertOnlySe(SeId.Cancel);
    }

    // ---- 結果画面 ----

    // 結果画面からの確定で、Confirmだけを1回鳴らす(EditModeではシーン遷移が例外になるため、そのログは無視する)
    [Test]
    public void 結果画面からの確定でConfirmを鳴らす()
    {
        LogAssert.ignoreFailingMessages = true;
        ClearAbilities();
        _resultState.Notify(BattleResult.PlayerVictory);
        _resultState.NotifyPresentationComplete();

        Tap(_keyboard.enterKey);

        AssertOnlySe(SeId.Confirm);
    }

    // 結果の演出中の確定では鳴らさない
    [Test]
    public void 結果の演出中の確定では鳴らさない()
    {
        ClearAbilities();
        _resultState.Notify(BattleResult.PlayerVictory);

        Tap(_keyboard.enterKey);

        AssertNoSe();
    }

    // ---- ヒット ----

    // 敵へのダメージで、DamageToEnemyだけを1回鳴らす(最小の1ダメージ)
    [Test]
    public void 敵へのダメージでDamageToEnemyを鳴らす()
    {
        Hit(Damage(_enemy0, 1));

        AssertOnlySe(SeId.DamageToEnemy);
    }

    // 味方へのダメージで、DamageToAllyだけを1回鳴らす(最小の1ダメージ)
    [Test]
    public void 味方へのダメージでDamageToAllyを鳴らす()
    {
        Hit(Damage(_ally0, 1));

        AssertOnlySe(SeId.DamageToAlly);
    }

    // ダメージ0では、敵でも味方でも鳴らさない
    [Test]
    public void ダメージ0では鳴らさない()
    {
        Hit(Damage(_enemy0, 0), Damage(_ally0, 0));

        AssertNoSe();
    }

    // 敵を倒すダメージでもDamageToEnemyを鳴らす
    [Test]
    public void 敵を倒すダメージでもDamageToEnemyを鳴らす()
    {
        Hit(Damage(_enemy0, 9999));

        Assert.IsFalse(_enemy0.IsAlive, "前提: 倒していること");
        AssertOnlySe(SeId.DamageToEnemy);
    }

    // 味方を倒すダメージでもDamageToAllyを鳴らす
    [Test]
    public void 味方を倒すダメージでもDamageToAllyを鳴らす()
    {
        Hit(Damage(_ally0, 9999));

        Assert.IsFalse(_ally0.IsAlive, "前提: 倒していること");
        AssertOnlySe(SeId.DamageToAlly);
    }

    // 1ヒットで複数の敵にダメージを与えても、DamageToEnemyは1回だけ
    [Test]
    public void 複数の敵へのダメージでもDamageToEnemyは1回()
    {
        Hit(Damage(_enemy0, 10), Damage(_enemy1, 20));

        AssertOnlySe(SeId.DamageToEnemy);
    }

    // 1ヒットで複数の味方がダメージを受けても、DamageToAllyは1回だけ
    [Test]
    public void 複数の味方へのダメージでもDamageToAllyは1回()
    {
        Hit(Damage(_ally0, 10), Damage(_ally1, 20));

        AssertOnlySe(SeId.DamageToAlly);
    }

    // 1ヒットにダメージ0の敵とダメージのある敵が混ざっていれば、DamageToEnemyを1回鳴らす
    [Test]
    public void ダメージ0の敵が混ざっていてもDamageToEnemyを鳴らす()
    {
        Hit(Damage(_enemy0, 0), Damage(_enemy1, 10));

        AssertOnlySe(SeId.DamageToEnemy);
    }

    // 回復で、Healだけを1回鳴らす(最小の1回復)
    [Test]
    public void 回復でHealを鳴らす()
    {
        _ally0.SetCurrentHp(50);

        Hit(Heal(_ally0, 1));

        AssertOnlySe(SeId.Heal);
    }

    // 敵の回復でもHealだけを1回鳴らす
    [Test]
    public void 敵の回復でもHealを鳴らす()
    {
        _enemy0.SetCurrentHp(50);

        Hit(Heal(_enemy0, 10));

        AssertOnlySe(SeId.Heal);
    }

    // 回復量が最大HPで頭打ちになるとき(満タンで1も増えないときを含む)もHealを鳴らす
    [TestCase(95)]
    [TestCase(100)]
    public void 最大HPで頭打ちの回復でもHealを鳴らす(int currentHp)
    {
        _ally0.SetCurrentHp(currentHp);

        Hit(Heal(_ally0, 10));

        AssertOnlySe(SeId.Heal);
    }

    // 回復量0では鳴らさない
    [Test]
    public void 回復量0では鳴らさない()
    {
        _ally0.SetCurrentHp(50);

        Hit(Heal(_ally0, 0));

        AssertNoSe();
    }

    // 戦闘不能の対象への回復では鳴らさない
    [Test]
    public void 戦闘不能の対象への回復では鳴らさない()
    {
        _ally0.SetCurrentHp(0);

        Hit(Heal(_ally0, 10));

        AssertNoSe();
    }

    // 戦闘不能の対象が混ざっていても、生きている対象への回復があればHealを1回鳴らす
    [Test]
    public void 戦闘不能の対象が混ざっていてもHealを鳴らす()
    {
        _ally0.SetCurrentHp(0);

        Hit(Heal(_ally0, 10), Heal(_ally1, 10));

        AssertOnlySe(SeId.Heal);
    }

    // 1ヒットで複数の対象を回復しても、Healは1回だけ
    [Test]
    public void 複数の対象への回復でもHealは1回()
    {
        Hit(Heal(_ally0, 10), Heal(_ally1, 10));

        AssertOnlySe(SeId.Heal);
    }

    // 1ヒットに敵へのダメージ・味方へのダメージ・回復が混ざっていれば、3種類をそれぞれ1回ずつ鳴らす
    [Test]
    public void ダメージと回復が混ざっていればそれぞれ1回鳴らす()
    {
        Hit(Damage(_enemy0, 10), Damage(_ally0, 10), Heal(_ally1, 10));

        _soundPlayer.Received(1).PlaySe(SeId.DamageToEnemy);
        _soundPlayer.Received(1).PlaySe(SeId.DamageToAlly);
        _soundPlayer.Received(1).PlaySe(SeId.Heal);
        _soundPlayer.Received(3).PlaySe(Arg.Any<SeId>());
    }

    // 複数ヒットのときは、ヒットごとに鳴らす
    [Test]
    public void 複数ヒットではヒットごとに鳴らす()
    {
        Request(new AbilityHit(new[] { Damage(_enemy0, 10) }), new AbilityHit(new[] { Damage(_enemy0, 10) }));

        _motionState.NotifyHit();
        _soundPlayer.Received(1).PlaySe(SeId.DamageToEnemy);
        _motionState.NotifyHit();

        _soundPlayer.Received(2).PlaySe(SeId.DamageToEnemy);
    }

    // 対象のいないヒットでは鳴らさない
    [Test]
    public void 対象のいないヒットでは鳴らさない()
    {
        Hit();

        AssertNoSe();
    }

    // モーションの要求だけ(まだヒットしていない)では鳴らさない
    [Test]
    public void モーションの要求だけでは鳴らさない()
    {
        Request(new AbilityHit(new[] { Damage(_enemy0, 10) }));

        AssertNoSe();
    }

    // モーションの終了では鳴らさない
    [Test]
    public void モーションの終了では鳴らさない()
    {
        Hit(Damage(_enemy0, 10));
        _soundPlayer.ClearReceivedCalls();

        _motionState.NotifyMotionFinished();

        AssertNoSe();
    }

    // ---- Dispose ----

    // Dispose後は、カーソル移動・Q/E・確認画面・確定・味方選択のキャンセルでは鳴らさない
    [Test]
    public void Dispose後は入力では鳴らさない()
    {
        _soundPlayer.ClearReceivedCalls();

        _trigger.Dispose();
        Tap(_keyboard.sKey);
        Tap(_keyboard.eKey);
        Press(_keyboard.dKey);
        Tap(_keyboard.sKey);
        Tap(_keyboard.enterKey);
        Release(_keyboard.dKey);
        Tap(_keyboard.enterKey);
        Assert.IsTrue(_menuManager.IsSelectingAlly.CurrentValue, "前提: 操作自体は効いていること");
        Tap(_keyboard.escapeKey);

        Assert.IsEmpty(_soundPlayer.ReceivedCalls());
    }

    // Dispose後は、ポーズの開始とポーズメニューの操作では鳴らさない
    [Test]
    public void Dispose後はポーズでは鳴らさない()
    {
        _soundPlayer.ClearReceivedCalls();

        _trigger.Dispose();
        _pauseState.Pause();
        _pauseMenuManager.MoveCursor(1);
        _pauseMenuManager.Confirm();
        _pauseMenuManager.Cancel();

        Assert.IsEmpty(_soundPlayer.ReceivedCalls());
    }

    // Dispose後は、ヒットでは鳴らさない
    [Test]
    public void Dispose後はヒットでは鳴らさない()
    {
        _soundPlayer.ClearReceivedCalls();

        _trigger.Dispose();
        Hit(Damage(_enemy0, 10), Damage(_ally0, 10), Heal(_ally1, 10));

        Assert.IsEmpty(_soundPlayer.ReceivedCalls());
    }

    // Dispose後は、結果画面からの確定では鳴らさない
    [Test]
    public void Dispose後は結果画面の確定では鳴らさない()
    {
        LogAssert.ignoreFailingMessages = true;
        ClearAbilities();
        _resultState.Notify(BattleResult.PlayerVictory);
        _resultState.NotifyPresentationComplete();
        _soundPlayer.ClearReceivedCalls();

        _trigger.Dispose();
        Tap(_keyboard.enterKey);

        Assert.IsEmpty(_soundPlayer.ReceivedCalls());
    }

    // ---- helpers ----

    BattleSoundTrigger CreateTrigger(ISoundPlayer soundPlayer) => new BattleSoundTrigger(
        _cursorSystem, _inspectCursorSystem, _menuManager, _pauseState, _pauseMenuManager, _resultManager, _motionState, soundPlayer);

    void AssertNoSe() => _soundPlayer.DidNotReceive().PlaySe(Arg.Any<SeId>());

    void AssertOnlySe(SeId id)
    {
        _soundPlayer.Received(1).PlaySe(id);
        _soundPlayer.Received(1).PlaySe(Arg.Any<SeId>());
    }

    void EnterAllySelect()
    {
        Tap(_keyboard.sKey);
        Tap(_keyboard.enterKey);
        Assert.IsTrue(_menuManager.IsSelectingAlly.CurrentValue, "前提: 味方選択に入っていること");
        _soundPlayer.ClearReceivedCalls();
    }

    void OpenInspect()
    {
        Press(_keyboard.dKey);
        Assert.IsTrue(_cursorSystem.IsInspectingStatus.CurrentValue, "前提: 確認画面の表示中であること");
        _soundPlayer.ClearReceivedCalls();
    }

    void OpenPause()
    {
        _pauseState.Pause();
        _soundPlayer.ClearReceivedCalls();
    }

    void ClearAbilities()
    {
        _ally0.Abilities = new List<AbilityDataAsset>();
        _menuManager.StartSelection(_ally0, _memberManager.Characters);
    }

    void Hit(params AbilityHitTargetDamage[] targetDamages)
    {
        Request(new AbilityHit(targetDamages));
        _motionState.NotifyHit();
    }

    void Request(params AbilityHit[] hits) =>
        _motionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", hits, AttributeType.None, AttackType.Melee));

    static AbilityHitTargetDamage Damage(CharacterStatus target, int amount) => new AbilityHitTargetDamage(target, amount);

    static AbilityHitTargetDamage Heal(CharacterStatus target, int amount) => new AbilityHitTargetDamage(target, amount, isHeal: true);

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
