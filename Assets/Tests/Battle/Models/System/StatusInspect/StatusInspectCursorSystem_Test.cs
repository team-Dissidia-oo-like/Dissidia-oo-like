using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// StatusInspectCursorSystem(バフ・デバフ確認画面の行・カーソル・展開状態)を検証する(ticket-274)。
// 仕様(Spec-Documents システム/バフ・デバフ確認.md・設計判断 D-184/D-185):
// - BattleCursorSystem.IsInspectingStatusがtrueの間だけ行(Rows)を持ち、W/S・Enterを受ける。falseに戻ると行は空・展開はリセット
// - キャラの行は 味方(パーティの並び順)→敵(A/B/Cの順)。戦闘不能のキャラは並ばない。開いたときのカーソルは先頭
// - W/Sは見えている行を上から順にたどり、端で止まる(回り込まない)
// - キャラの行でEnter → その下にそのキャラの効果が付与順に開く。効果の行でEnter → 説明文が開く(説明文は行にならない)
// - 開けるのはキャラ・効果ともに同時に1つだけ。開閉してもカーソルは押した項目の上に残る
// - キャラの行は確認モードに入った瞬間、効果の行はキャラを開いた瞬間の写しで、表示中は効果の変化に追従しない
// - (ticket-364) キャラを開くと、そのキャラの特殊パラメータの行が効果の行より上に並ぶ。特殊パラメータの行でEnter → 説明文が開く。
//   開いている説明文は特殊パラメータ・効果を通して同時に1つだけ
[TestFixture]
public class StatusInspectCursorSystem_Test : InputTestFixture
{
    Keyboard _keyboard;
    List<Object> _created;

    CharacterStatus _ally0;
    CharacterStatus _ally1;
    CharacterStatus _enemy0;
    CharacterStatus _enemy1;

    BattleMemberManager _battleMemberManager;
    StatusEffectManager _statusEffectManager;
    BattleInput _battleInput;
    BattleMenuManager _battleMenuManager;
    BattleCursorSystem _battleCursorSystem;
    StatusInspectCursorSystem _system;

    AbilityDataAsset _singleAbility;
    AbilityDataAsset _singleAllyAbility;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _created = new List<Object>();

        // 味方2体(パーティの並び順 0,1)・敵2体(A,B)。BattleSetupDataへ渡す順とPartyIndexの順は揃えておく
        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair>
            {
                new PlayerDataPositionPair(CreatePlayerData("勇者"), 0),
                new PlayerDataPositionPair(CreatePlayerData("魔導士"), 1),
            },
            new List<EnemyDataPositionPair>
            {
                new EnemyDataPositionPair(CreateEnemyData("スライム"), 0),
                new EnemyDataPositionPair(CreateEnemyData("ゴブリン"), 1),
            });
        _battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(_battleMemberManager, new TurnOrderCalculator());
        _statusEffectManager = new StatusEffectManager(turnManager, _battleMemberManager);

        var players = _battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Player).OrderBy(c => c.PartyIndex).ToList();
        var enemies = _battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).OrderBy(c => c.PartyIndex).ToList();
        _ally0 = players[0];
        _ally1 = players[1];
        _enemy0 = enemies[0];
        _enemy1 = enemies[1];

        // Ability構成: index0=Single, index1=SingleAlly
        _singleAbility = CreateAbility(AbilityTarget.Single);
        _singleAllyAbility = CreateAbility(AbilityTarget.SingleAlly);
        _ally0.Abilities = new List<AbilityDataAsset> { _singleAbility, _singleAllyAbility };

        _battleMenuManager = new BattleMenuManager();
        _battleMenuManager.StartSelection(_ally0, _battleMemberManager.Characters);

        _battleInput = new BattleInput();
        _battleCursorSystem = new BattleCursorSystem(_battleInput, _battleMenuManager);
        _system = new StatusInspectCursorSystem(_battleInput, _battleCursorSystem, _battleMemberManager, _statusEffectManager);
    }

    public override void TearDown()
    {
        _battleInput?.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        base.TearDown();
    }

    // ---- 開閉 ----

    // 確認画面を一度も開いていない構築直後は、行が1件も無い
    [Test]
    public void 構築直後は行が空()
    {
        Assert.AreEqual(0, _system.Rows.CurrentValue.Count);
    }

    // Dを押して確認画面になると、生存しているキャラの数だけ行ができる
    [Test]
    public void Dを押すと生存キャラの数だけ行ができる()
    {
        Press(_keyboard.dKey);

        Assert.AreEqual(4, _system.Rows.CurrentValue.Count);
    }

    // Dを押して確認画面になった直後の行は、すべてキャラの行である
    [Test]
    public void Dを押した直後の行はすべてキャラの行()
    {
        Press(_keyboard.dKey);

        Assert.IsTrue(_system.Rows.CurrentValue.All(r => r.IsCharacter));
    }

    // Dを押して確認画面になった直後の行は、すべて閉じている
    [Test]
    public void Dを押した直後の行はすべて閉じている()
    {
        Press(_keyboard.dKey);

        Assert.IsTrue(_system.Rows.CurrentValue.All(r => !r.IsExpanded));
    }

    // キャラの行は 味方(パーティの並び順)→敵(A/B/Cの順) に並ぶ
    [Test]
    public void キャラの行は味方のパーティ順から敵のABC順に並ぶ()
    {
        Press(_keyboard.dKey);

        CollectionAssert.AreEqual(
            new[] { _ally0, _ally1, _enemy0, _enemy1 },
            _system.Rows.CurrentValue.Select(r => r.Character));
    }

    // 戦闘不能の味方は一覧に並ばない
    [Test]
    public void 戦闘不能の味方は並ばない()
    {
        _ally1.SetCurrentHp(0);

        Press(_keyboard.dKey);

        CollectionAssert.AreEqual(
            new[] { _ally0, _enemy0, _enemy1 },
            _system.Rows.CurrentValue.Select(r => r.Character));
    }

    // 戦闘不能の敵は一覧に並ばない
    [Test]
    public void 戦闘不能の敵は並ばない()
    {
        _enemy0.SetCurrentHp(0);

        Press(_keyboard.dKey);

        CollectionAssert.AreEqual(
            new[] { _ally0, _ally1, _enemy1 },
            _system.Rows.CurrentValue.Select(r => r.Character));
    }

    // 確認画面を開いたときのカーソルは先頭(味方の1人目)
    [Test]
    public void 開いたときのカーソルは先頭()
    {
        Press(_keyboard.dKey);

        Assert.AreEqual(0, _system.CursorIndex.CurrentValue);
    }

    // Sを押したままDを押して開いても、カーソルは先頭のまま(押しっぱなしのSで1つ進まない)
    [Test]
    public void Sを押したままDを押して開いてもカーソルは先頭()
    {
        Press(_keyboard.sKey);

        Press(_keyboard.dKey);
        Assert.AreEqual(4, _system.Rows.CurrentValue.Count, "事前条件として確認画面が開いていないとこのテストの意味がないため");

        Assert.AreEqual(0, _system.CursorIndex.CurrentValue);
    }

    // Dを離すと、行は空に戻る
    [Test]
    public void Dを離すと行が空になる()
    {
        Press(_keyboard.dKey);

        Release(_keyboard.dKey);

        Assert.AreEqual(0, _system.Rows.CurrentValue.Count);
    }

    // キャラを開いた状態でDを離してから再び開くと、すべて閉じた状態に戻っている
    [Test]
    public void 開いていた項目は閉じてから再び開くとすべて閉じている()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        Release(_keyboard.dKey);

        Press(_keyboard.dKey);

        Assert.AreEqual(4, _system.Rows.CurrentValue.Count);
        Assert.IsTrue(_system.Rows.CurrentValue.All(r => r.IsCharacter && !r.IsExpanded));
    }

    // カーソルを動かした状態でDを離してから再び開くと、カーソルは先頭に戻っている
    [Test]
    public void カーソルを動かしてから閉じて再び開くとカーソルは先頭()
    {
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey);
        Release(_keyboard.dKey);

        Press(_keyboard.dKey);

        Assert.AreEqual(0, _system.CursorIndex.CurrentValue);
    }

    // AとDを同時に押しているときは確認画面にならず、行は空のまま
    [Test]
    public void AとDを同時に押すと行は空のまま()
    {
        Press(_keyboard.aKey);
        Press(_keyboard.dKey);

        Assert.AreEqual(0, _system.Rows.CurrentValue.Count);
    }

    // State B(味方ターゲット選択中)でDを押しても確認画面にならず、行は空のまま
    [Test]
    public void StateBでDを押しても行は空のまま()
    {
        PressAndRelease(_keyboard.sKey); // Ability 0(Single) -> 1(SingleAlly)
        PressAndRelease(_keyboard.enterKey); // State Bへ遷移
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "事前条件としてState Bへ遷移していないとこのテストの意味がないため");

        Press(_keyboard.dKey);

        Assert.AreEqual(0, _system.Rows.CurrentValue.Count);
    }

    // アビリティ一覧が出ていない(確定後)ときにDを押しても確認画面にならず、行は空のまま
    [Test]
    public void アビリティ一覧が出ていないときにDを押しても行は空のまま()
    {
        PressAndRelease(_keyboard.enterKey); // Singleで確定 → 一覧クリア
        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件として一覧が空になっていないとこのテストの意味がないため");

        Press(_keyboard.dKey);

        Assert.AreEqual(0, _system.Rows.CurrentValue.Count);
    }

    // Dを押したまま次の手番で一覧が出ると、その時点で確認画面になり行ができる
    [Test]
    public void Dを押したまま次の手番で一覧が出ると行ができる()
    {
        PressAndRelease(_keyboard.enterKey); // Singleで確定 → 一覧クリア
        Press(_keyboard.dKey);
        Assert.AreEqual(0, _system.Rows.CurrentValue.Count, "事前条件として一覧が無い間は行が空になっていないとこのテストの意味がないため");

        _battleMenuManager.StartSelection(_ally0, _battleMemberManager.Characters); // 次の手番

        Assert.AreEqual(4, _system.Rows.CurrentValue.Count);
    }

    // ---- カーソル移動 ----

    // 確認中にSを押すと、カーソルが1つ下の行へ動く
    [Test]
    public void Sでカーソルが1つ下へ動く()
    {
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(1, _system.CursorIndex.CurrentValue);
    }

    // 確認中にWを押すと、カーソルが1つ上の行へ動く
    [Test]
    public void Wでカーソルが1つ上へ動く()
    {
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey); // 0 -> 2

        PressAndRelease(_keyboard.wKey);

        Assert.AreEqual(1, _system.CursorIndex.CurrentValue);
    }

    // 先頭でWを押しても、カーソルは先頭で止まり末尾へ回り込まない
    [Test]
    public void 先頭でWを押しても回り込まず先頭のまま()
    {
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.wKey);

        Assert.AreEqual(0, _system.CursorIndex.CurrentValue);
    }

    // 末尾でSを押しても、カーソルは末尾で止まり先頭へ回り込まない
    [Test]
    public void 末尾でSを押しても回り込まず末尾のまま()
    {
        Press(_keyboard.dKey);
        for (var i = 0; i < 3; i++)
        {
            PressAndRelease(_keyboard.sKey); // 0 -> 3(末尾)
        }
        Assert.AreEqual(3, _system.CursorIndex.CurrentValue, "事前条件として末尾に到達していないとこのテストの意味がないため");

        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(3, _system.CursorIndex.CurrentValue);
    }

    // キャラを開いているときは、その効果の行もカーソルでたどれる(見えている項目を上から順にたどる)
    [Test]
    public void 開いたキャラの効果の行にもカーソルが止まる()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く

        PressAndRelease(_keyboard.sKey);

        Assert.IsFalse(_system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].IsCharacter);
    }

    // キャラを開いているときの末尾は、増えた効果の行も含めた最後の行になる
    [Test]
    public void キャラを開いているときは効果の行の分だけ下へ進める()
    {
        Apply(_enemy1, CreateBuff("加速"));
        Apply(_enemy1, CreateDebuff("毒"));
        Press(_keyboard.dKey);
        for (var i = 0; i < 3; i++)
        {
            PressAndRelease(_keyboard.sKey); // 0 -> 3(ゴブリン)
        }
        PressAndRelease(_keyboard.enterKey); // ゴブリンを開く → 行は6件

        for (var i = 0; i < 5; i++)
        {
            PressAndRelease(_keyboard.sKey);
        }

        Assert.AreEqual(5, _system.CursorIndex.CurrentValue);
    }

    // ---- キャラの開閉 ----

    // キャラの行でEnterを押すと、そのキャラの行が開いた状態になる
    [Test]
    public void キャラの行でEnterを押すと開く()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(_system.Rows.CurrentValue[0].IsExpanded);
    }

    // キャラの行を開くと、その直下にそのキャラの効果の行が付与順に並ぶ
    [Test]
    public void キャラを開くと直下に効果の行が付与順に並ぶ()
    {
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally0, CreateDebuff("毒"));
        Apply(_ally0, CreateBuff("気合"));
        var expected = _statusEffectManager.GetActiveEffects(_ally0.Id).OrderBy(e => e.AppliedOrder).ToList();
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey); // 勇者を開く

        var rows = _system.Rows.CurrentValue;
        CollectionAssert.AreEqual(expected, new[] { rows[1].Effect, rows[2].Effect, rows[3].Effect });
    }

    // キャラの行を開いても、効果の行の後ろには残りのキャラの行が元の順のまま続く
    [Test]
    public void キャラを開いても効果の行の後ろに残りのキャラの行が続く()
    {
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally0, CreateDebuff("毒"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey); // 勇者を開く

        var rows = _system.Rows.CurrentValue;
        Assert.AreEqual(6, rows.Count);
        CollectionAssert.AreEqual(
            new[] { _ally1, _enemy0, _enemy1 },
            new[] { rows[3].Character, rows[4].Character, rows[5].Character });
    }

    // キャラを開いたときに並ぶ効果の行は、すべて効果の行(キャラの行ではない)
    [Test]
    public void キャラを開いたときに並ぶ行は効果の行()
    {
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally0, CreateDebuff("毒"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        var rows = _system.Rows.CurrentValue;
        Assert.IsFalse(rows[1].IsCharacter);
        Assert.IsFalse(rows[2].IsCharacter);
    }

    // キャラを開いたときに並ぶ効果の行は、どれも閉じている(説明文は開いていない)
    [Test]
    public void キャラを開いたときの効果の行は閉じている()
    {
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally0, CreateDebuff("毒"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        var rows = _system.Rows.CurrentValue;
        Assert.IsFalse(rows[1].IsExpanded);
        Assert.IsFalse(rows[2].IsExpanded);
    }

    // 敵の行でも、Enterで開くとその敵の効果の行が直下に並ぶ
    [Test]
    public void 敵の行を開くとその敵の効果の行が並ぶ()
    {
        var poison = CreateDebuff("毒");
        Apply(_enemy0, poison);
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey); // 0 -> 2(スライム)

        PressAndRelease(_keyboard.enterKey);

        Assert.AreSame(poison, _system.Rows.CurrentValue[3].Effect.Asset);
    }

    // 何も付いていないキャラを開くと、開いた状態にはなるが効果の行は増えない
    [Test]
    public void 何も付いていないキャラを開くと開いた状態になる()
    {
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(_system.Rows.CurrentValue[0].IsExpanded);
    }

    // 何も付いていないキャラを開いても、効果の行は1件も増えない
    [Test]
    public void 何も付いていないキャラを開いても行は増えない()
    {
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(4, _system.Rows.CurrentValue.Count);
    }

    // 他のキャラにだけ効果が付いているとき、何も付いていないキャラを開いても他キャラの効果は並ばない
    [Test]
    public void 他キャラの効果は開いたキャラの下に並ばない()
    {
        Apply(_ally1, CreateBuff("加速"));
        Apply(_enemy0, CreateDebuff("毒"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey); // 勇者(効果なし)を開く

        Assert.AreEqual(4, _system.Rows.CurrentValue.Count);
    }

    // 開いているキャラの行でもう一度Enterを押すと閉じ、効果の行が消える
    [Test]
    public void 開いているキャラでもう一度Enterを押すと閉じる()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(4, _system.Rows.CurrentValue.Count);
        Assert.IsFalse(_system.Rows.CurrentValue[0].IsExpanded);
    }

    // 別のキャラを開くと、前に開いていたキャラは閉じる(同時に開けるキャラは1つだけ)
    [Test]
    public void 別のキャラを開くと前のキャラは閉じる()
    {
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally1, CreateDebuff("毒"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く → [勇者, 加速, 魔導士, ...]
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey); // 0 -> 2(魔導士)

        PressAndRelease(_keyboard.enterKey); // 魔導士を開く

        var rows = _system.Rows.CurrentValue;
        var ally0Row = rows.First(r => r.IsCharacter && r.Character == _ally0);
        Assert.IsFalse(ally0Row.IsExpanded);
    }

    // 別のキャラを開くと、前に開いていたキャラの効果の行は消え、新しく開いたキャラの効果の行だけが並ぶ
    [Test]
    public void 別のキャラを開くと前のキャラの効果の行は消える()
    {
        var haste = CreateBuff("加速");
        var poison = CreateDebuff("毒");
        Apply(_ally0, haste);
        Apply(_ally1, poison);
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey); // 0 -> 2(魔導士)

        PressAndRelease(_keyboard.enterKey); // 魔導士を開く

        var effectAssets = _system.Rows.CurrentValue.Where(r => !r.IsCharacter).Select(r => r.Effect.Asset).ToList();
        CollectionAssert.AreEqual(new StatusEffectDataAsset[] { poison }, effectAssets);
    }

    // キャラを開閉しても、カーソルはEnterを押したキャラの行の上に残る(開いたとき)
    [Test]
    public void キャラを開いてもカーソルは押したキャラの上に残る()
    {
        Apply(_ally1, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey); // 0 -> 1(魔導士)

        PressAndRelease(_keyboard.enterKey);

        Assert.AreSame(_ally1, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character);
    }

    // キャラを開閉しても、カーソルはEnterを押したキャラの行の上に残る(閉じたとき)
    [Test]
    public void キャラを閉じてもカーソルは押したキャラの上に残る()
    {
        Apply(_ally1, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey); // 0 -> 1(魔導士)
        PressAndRelease(_keyboard.enterKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(1, _system.CursorIndex.CurrentValue);
    }

    // 上のキャラが開いている状態で下のキャラを開くと、上のキャラが閉じて行がずれても、カーソルは押したキャラの上に残る
    [Test]
    public void 上のキャラが閉じて行がずれてもカーソルは押したキャラの上に残る()
    {
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally0, CreateDebuff("毒"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く → [勇者, 加速, 毒, 魔導士, スライム, ゴブリン]
        for (var i = 0; i < 4; i++)
        {
            PressAndRelease(_keyboard.sKey); // 0 -> 4(スライム)
        }
        Assert.AreSame(_enemy0, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character, "事前条件としてカーソルがスライムの行にないとこのテストの意味がないため");

        PressAndRelease(_keyboard.enterKey); // スライムを開く → 勇者は閉じる

        Assert.AreSame(_enemy0, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character);
    }

    // ---- 効果(説明文)の開閉 ----

    // 効果の行でEnterを押すと、その効果の行が開いた状態になる
    [Test]
    public void 効果の行でEnterを押すと開く()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        PressAndRelease(_keyboard.sKey); // 加速の行へ

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // 効果の行を開いても(説明文は行にならないので)行の数は変わらない
    [Test]
    public void 効果の行を開いても行の数は変わらない()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(5, _system.Rows.CurrentValue.Count);
    }

    // 効果の行を開いた後のSは、説明文に止まらず次の行へ進む
    [Test]
    public void 効果の行を開いた後のSは次の行へ進む()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く → [勇者, 加速, 魔導士, ...]
        PressAndRelease(_keyboard.sKey); // 加速の行へ
        PressAndRelease(_keyboard.enterKey); // 加速の説明文を開く

        PressAndRelease(_keyboard.sKey);

        Assert.AreSame(_ally1, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character);
    }

    // 開いている効果の行でもう一度Enterを押すと閉じる
    [Test]
    public void 開いている効果でもう一度Enterを押すと閉じる()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsFalse(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // 効果の行を開閉しても、カーソルはEnterを押した効果の行の上に残る
    [Test]
    public void 効果を開いてもカーソルは押した効果の上に残る()
    {
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally0, CreateDebuff("毒"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey); // 毒の行へ

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(2, _system.CursorIndex.CurrentValue);
    }

    // 効果の行を開いても、その効果を持つキャラの行は開いたまま
    [Test]
    public void 効果を開いてもキャラは開いたまま()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(_system.Rows.CurrentValue[0].IsExpanded);
    }

    // 別の効果を開くと、前に開いていた効果は閉じる(同時に開ける説明文は1つだけ)
    [Test]
    public void 別の効果を開くと前の効果は閉じる()
    {
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally0, CreateDebuff("毒"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        PressAndRelease(_keyboard.sKey); // 加速の行へ
        PressAndRelease(_keyboard.enterKey); // 加速の説明文を開く
        PressAndRelease(_keyboard.sKey); // 毒の行へ

        PressAndRelease(_keyboard.enterKey); // 毒の説明文を開く

        var rows = _system.Rows.CurrentValue;
        Assert.IsFalse(rows[1].IsExpanded);
        Assert.IsTrue(rows[2].IsExpanded);
    }

    // キャラを閉じてから開き直すと、そのキャラの効果の説明文は閉じている
    [Test]
    public void キャラを閉じて開き直すと効果は閉じている()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        PressAndRelease(_keyboard.sKey); // 加速の行へ
        PressAndRelease(_keyboard.enterKey); // 加速の説明文を開く
        PressAndRelease(_keyboard.wKey); // 勇者の行へ
        PressAndRelease(_keyboard.enterKey); // 勇者を閉じる

        PressAndRelease(_keyboard.enterKey); // 勇者を開き直す

        Assert.IsFalse(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // 説明文を開いたまま別のキャラを開くと、前のキャラは説明文ごと閉じる(戻って開き直しても説明文は閉じている)
    [Test]
    public void 別のキャラを開くと前のキャラの説明文ごと閉じる()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く → [勇者, 加速, 魔導士, ...]
        PressAndRelease(_keyboard.sKey); // 加速の行へ
        PressAndRelease(_keyboard.enterKey); // 加速の説明文を開く
        PressAndRelease(_keyboard.sKey); // 魔導士の行へ
        PressAndRelease(_keyboard.enterKey); // 魔導士を開く → 勇者は閉じる
        PressAndRelease(_keyboard.wKey); // 勇者の行へ

        PressAndRelease(_keyboard.enterKey); // 勇者を開き直す

        Assert.IsFalse(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // ---- 開いた瞬間の写し(D-184) ----

    // 確認画面を開いた後・キャラを開く前に付いた効果は、キャラを開いた時点で並ぶ(効果の行はキャラを開いた瞬間に写す)
    [Test]
    public void 確認画面を開いた後に付いた効果もキャラを開いた時点で並ぶ()
    {
        Press(_keyboard.dKey);
        Apply(_ally0, CreateBuff("加速"));

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(5, _system.Rows.CurrentValue.Count);
    }

    // キャラを開いた後に効果が付いても、行は増えない(表示中は効果の変化に追従しない)
    [Test]
    public void キャラを開いた後に効果が付いても行は増えない()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);

        Apply(_ally0, CreateDebuff("毒"));

        Assert.AreEqual(5, _system.Rows.CurrentValue.Count);
    }

    // キャラを開いた後に効果が外れても、行は減らない(表示中は効果の変化に追従しない)
    [Test]
    public void キャラを開いた後に効果が外れても行は減らない()
    {
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);

        _statusEffectManager.TryRemoveOneBuff(_ally0.Id);

        Assert.AreEqual(5, _system.Rows.CurrentValue.Count);
    }

    // 上限(10件)まで効果が付いているキャラを開くと、10件すべての効果の行が並ぶ
    [Test]
    public void 上限の10件が付いたキャラを開くと10件すべて並ぶ()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount; i++)
        {
            Apply(_ally0, CreateBuff($"バフ{i}"));
        }
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(4 + 10, _system.Rows.CurrentValue.Count);
    }

    // ---- 特殊パラメータ(ボルテージ)の行(ticket-364) ----

    // 特殊パラメータを持つキャラでも、開く前(Dを押した直後)は特殊パラメータの行は並ばない
    [Test]
    public void 特殊パラメータを持つキャラでも開く前は特殊パラメータの行は並ばない()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));

        Press(_keyboard.dKey);

        Assert.IsFalse(_system.Rows.CurrentValue.Any(r => r.IsSpecialParameter));
    }

    // 特殊パラメータを1つ持つキャラを開くと、キャラの行の直下にその特殊パラメータの行が並ぶ
    [Test]
    public void 特殊パラメータを持つキャラを開くとキャラの直下に特殊パラメータの行が並ぶ()
    {
        var voltage = CreateSpecialParameter("ボルテージ");
        GiveSpecialParameters(_ally0, voltage);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey); // 勇者を開く

        Assert.AreSame(voltage, _system.Rows.CurrentValue[1].SpecialParameter);
    }

    // 特殊パラメータだけを持つ(効果が付いていない)キャラを開くと、特殊パラメータの数だけ行が増える
    [Test]
    public void 効果の無いキャラを開くと特殊パラメータの数だけ行が増える()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(4 + 1, _system.Rows.CurrentValue.Count);
    }

    // 特殊パラメータの行は、キャラの行としても効果の行としても扱われない
    [Test]
    public void 特殊パラメータの行はキャラの行ではない()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        var row = _system.Rows.CurrentValue[1];
        Assert.IsTrue(row.IsSpecialParameter);
        Assert.IsFalse(row.IsCharacter);
    }

    // 特殊パラメータの行は効果の行ではない(効果を持たない)
    [Test]
    public void 特殊パラメータの行は効果を持たない()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsNull(_system.Rows.CurrentValue[1].Effect);
    }

    // 特殊パラメータの行の持ち主は、開いたキャラ
    [Test]
    public void 特殊パラメータの行の持ち主は開いたキャラ()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreSame(_ally0, _system.Rows.CurrentValue[1].Character);
    }

    // 特殊パラメータと効果の両方を持つキャラを開くと、特殊パラメータの行が効果の行より上に並ぶ
    [Test]
    public void 特殊パラメータの行は効果の行より上に並ぶ()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Apply(_ally0, CreateBuff("加速"));
        Apply(_ally0, CreateDebuff("毒"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey); // → [勇者, ボルテージ, 加速, 毒, 魔導士, スライム, ゴブリン]

        var rows = _system.Rows.CurrentValue;
        CollectionAssert.AreEqual(
            new[] { "character", "special", "effect", "effect", "character" },
            rows.Take(5).Select(r => r.IsCharacter ? "character" : r.IsSpecialParameter ? "special" : "effect"));
    }

    // 特殊パラメータを複数持つキャラを開くと、キャラに設定された順にすべて並ぶ
    [Test]
    public void 特殊パラメータを複数持つキャラを開くと設定順にすべて並ぶ()
    {
        var first = CreateSpecialParameter("ボルテージ");
        var second = CreateSpecialParameter("チャージ");
        GiveSpecialParameters(_ally0, first, second);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        var rows = _system.Rows.CurrentValue;
        CollectionAssert.AreEqual(new[] { first, second }, new[] { rows[1].SpecialParameter, rows[2].SpecialParameter });
    }

    // 特殊パラメータを持たないキャラを開いても、特殊パラメータの行は並ばない(他のキャラが持っていても)
    [Test]
    public void 特殊パラメータを持たないキャラを開いても特殊パラメータの行は並ばない()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Apply(_ally1, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey); // 魔導士の行へ

        PressAndRelease(_keyboard.enterKey); // 魔導士を開く

        Assert.IsFalse(_system.Rows.CurrentValue.Any(r => r.IsSpecialParameter));
    }

    // 敵が特殊パラメータを持つ場合も、その敵を開くと特殊パラメータの行が並ぶ
    [Test]
    public void 特殊パラメータを持つ敵を開くと特殊パラメータの行が並ぶ()
    {
        var voltage = CreateSpecialParameter("ボルテージ");
        GiveSpecialParameters(_enemy0, voltage);
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey); // スライムの行へ

        PressAndRelease(_keyboard.enterKey);

        Assert.AreSame(voltage, _system.Rows.CurrentValue[3].SpecialParameter);
    }

    // キャラを開いた直後の特殊パラメータの行は、説明文が閉じている
    [Test]
    public void キャラを開いた直後の特殊パラメータの行は閉じている()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsFalse(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // キャラの行からSを押すと、カーソルは特殊パラメータの行に止まる
    [Test]
    public void キャラの行からSを押すと特殊パラメータの行に止まる()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);

        PressAndRelease(_keyboard.sKey);

        Assert.IsTrue(_system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].IsSpecialParameter);
    }

    // 最後のキャラが特殊パラメータを持っていて開いているとき、Sを押し続けるとカーソルは最後の特殊パラメータの行で止まる
    [Test]
    public void 最後のキャラの特殊パラメータの行でSを押してもそれ以上進まない()
    {
        GiveSpecialParameters(_enemy1, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        for (var i = 0; i < 3; i++)
        {
            PressAndRelease(_keyboard.sKey); // 0 -> 3(ゴブリン)
        }
        PressAndRelease(_keyboard.enterKey); // ゴブリンを開く → [勇者, 魔導士, スライム, ゴブリン, ボルテージ]

        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey);

        Assert.AreEqual(4, _system.CursorIndex.CurrentValue);
    }

    // ---- 特殊パラメータ(説明文)の開閉 ----

    // 特殊パラメータの行でEnterを押すと、その行の説明文が開く
    [Test]
    public void 特殊パラメータの行でEnterを押すと開く()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        PressAndRelease(_keyboard.sKey); // ボルテージの行へ

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // 開いている特殊パラメータの行でもう一度Enterを押すと閉じる
    [Test]
    public void 開いている特殊パラメータでもう一度Enterを押すと閉じる()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // 開く

        PressAndRelease(_keyboard.enterKey); // 閉じる

        Assert.IsFalse(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // 特殊パラメータの行を開いても(説明文は行にならないので)行の数は変わらない
    [Test]
    public void 特殊パラメータの行を開いても行の数は変わらない()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(5, _system.Rows.CurrentValue.Count);
    }

    // 特殊パラメータの行を開いても、カーソルはその特殊パラメータの行の上に残る
    [Test]
    public void 特殊パラメータを開いてもカーソルは押した行の上に残る()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(1, _system.CursorIndex.CurrentValue);
    }

    // 特殊パラメータの行を開いても、持ち主のキャラの行は開いたまま
    [Test]
    public void 特殊パラメータを開いてもキャラは開いたまま()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(_system.Rows.CurrentValue[0].IsExpanded);
    }

    // 特殊パラメータの行を開いた後のSは、説明文に止まらず次の行(効果の行)へ進む
    [Test]
    public void 特殊パラメータを開いた後のSは次の行へ進む()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // → [勇者, ボルテージ, 加速, ...]
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // ボルテージの説明文を開く

        PressAndRelease(_keyboard.sKey);

        Assert.IsNotNull(_system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Effect);
    }

    // 特殊パラメータの説明文を開いた状態で効果の行を開くと、特殊パラメータの説明文は閉じる(説明文は同時に1つだけ)
    [Test]
    public void 特殊パラメータを開いた後に効果を開くと特殊パラメータは閉じる()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // → [勇者, ボルテージ, 加速, ...]
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // ボルテージを開く
        PressAndRelease(_keyboard.sKey);

        PressAndRelease(_keyboard.enterKey); // 加速を開く

        var rows = _system.Rows.CurrentValue;
        Assert.IsFalse(rows[1].IsExpanded);
        Assert.IsTrue(rows[2].IsExpanded);
    }

    // 効果の説明文を開いた状態で特殊パラメータの行を開くと、効果の説明文は閉じる(説明文は同時に1つだけ)
    [Test]
    public void 効果を開いた後に特殊パラメータを開くと効果は閉じる()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // → [勇者, ボルテージ, 加速, ...]
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // 加速を開く
        PressAndRelease(_keyboard.wKey);

        PressAndRelease(_keyboard.enterKey); // ボルテージを開く

        var rows = _system.Rows.CurrentValue;
        Assert.IsTrue(rows[1].IsExpanded);
        Assert.IsFalse(rows[2].IsExpanded);
    }

    // 特殊パラメータを複数持つキャラで別の特殊パラメータを開くと、前に開いていた特殊パラメータは閉じる
    [Test]
    public void 別の特殊パラメータを開くと前の特殊パラメータは閉じる()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"), CreateSpecialParameter("チャージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // → [勇者, ボルテージ, チャージ, ...]
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // ボルテージを開く
        PressAndRelease(_keyboard.sKey);

        PressAndRelease(_keyboard.enterKey); // チャージを開く

        var rows = _system.Rows.CurrentValue;
        Assert.IsFalse(rows[1].IsExpanded);
        Assert.IsTrue(rows[2].IsExpanded);
    }

    // 特殊パラメータの説明文を開いたままキャラを閉じて開き直すと、特殊パラメータの説明文は閉じている
    [Test]
    public void キャラを閉じて開き直すと特殊パラメータは閉じている()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // ボルテージを開く
        PressAndRelease(_keyboard.wKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を閉じる

        PressAndRelease(_keyboard.enterKey); // 勇者を開き直す

        Assert.IsFalse(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // 2体が同じ特殊パラメータのアセットを持つとき、片方で説明文を開いたまま別のキャラを開くと、別のキャラの特殊パラメータは閉じている
    [Test]
    public void 同じ特殊パラメータを持つ別のキャラを開くと特殊パラメータは閉じている()
    {
        var voltage = CreateSpecialParameter("ボルテージ");
        GiveSpecialParameters(_ally0, voltage);
        GiveSpecialParameters(_ally1, voltage);
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く → [勇者, ボルテージ, 魔導士, ...]
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // 勇者のボルテージを開く
        PressAndRelease(_keyboard.sKey); // 魔導士の行へ

        PressAndRelease(_keyboard.enterKey); // 魔導士を開く → [勇者, 魔導士, ボルテージ, ...]

        Assert.IsFalse(_system.Rows.CurrentValue[2].IsExpanded);
    }

    // 特殊パラメータの説明文を開いたままDを離して開き直し、キャラを開くと、特殊パラメータの説明文は閉じている
    [Test]
    public void 確認画面を閉じて開き直すと特殊パラメータは閉じている()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // ボルテージを開く
        Release(_keyboard.dKey);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey); // 勇者を開く

        Assert.IsFalse(_system.Rows.CurrentValue[1].IsExpanded);
    }

    // ---- 特殊パラメータの行があるときのカーソル位置 ----

    // 特殊パラメータを持つ上のキャラが開いている状態で下のキャラを開くと、上のキャラが閉じて行がずれても、カーソルは押したキャラの上に残る
    [Test]
    public void 特殊パラメータを持つ上のキャラが閉じて行がずれてもカーソルは押したキャラの上に残る()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く → [勇者, ボルテージ, 魔導士, スライム, ゴブリン]
        for (var i = 0; i < 3; i++)
        {
            PressAndRelease(_keyboard.sKey); // 0 -> 3(スライム)
        }
        Assert.AreSame(_enemy0, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character, "事前条件としてカーソルがスライムの行にないとこのテストの意味がないため");

        PressAndRelease(_keyboard.enterKey); // スライムを開く → 勇者は閉じる

        Assert.AreSame(_enemy0, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character);
    }

    // 特殊パラメータと効果の両方を持つ上のキャラが開いている状態で下のキャラを開いても、カーソルは押したキャラの上に残る
    [Test]
    public void 特殊パラメータと効果を持つ上のキャラが閉じて行がずれてもカーソルは押したキャラの上に残る()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"), CreateSpecialParameter("チャージ"));
        Apply(_ally0, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // → [勇者, ボルテージ, チャージ, 加速, 魔導士, スライム, ゴブリン]
        for (var i = 0; i < 6; i++)
        {
            PressAndRelease(_keyboard.sKey); // 0 -> 6(ゴブリン)
        }
        Assert.AreSame(_enemy1, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character, "事前条件としてカーソルがゴブリンの行にないとこのテストの意味がないため");

        PressAndRelease(_keyboard.enterKey); // ゴブリンを開く → 勇者は閉じる

        Assert.AreSame(_enemy1, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character);
    }

    // 上のキャラが特殊パラメータを持って開いている状態で下のキャラを開いたとき、カーソルの行はキャラの行(特殊パラメータの行ではない)
    [Test]
    public void 特殊パラメータを持つ上のキャラが閉じたときカーソルの行はキャラの行()
    {
        GiveSpecialParameters(_ally0, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く → [勇者, ボルテージ, 魔導士, ...]
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey); // 魔導士の行へ

        PressAndRelease(_keyboard.enterKey); // 魔導士を開く → 勇者は閉じる → [勇者, 魔導士, ...]

        Assert.IsTrue(_system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].IsCharacter);
    }

    // 下のキャラ(特殊パラメータ持ち)を開いた状態で上のキャラを開くと、カーソルは押した上のキャラの上に残る
    [Test]
    public void 特殊パラメータを持つ下のキャラが開いた状態で上のキャラを開くとカーソルは押したキャラの上に残る()
    {
        GiveSpecialParameters(_enemy0, CreateSpecialParameter("ボルテージ"));
        Apply(_ally1, CreateBuff("加速"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey); // スライムの行へ
        PressAndRelease(_keyboard.enterKey); // スライムを開く → [勇者, 魔導士, スライム, ボルテージ, ゴブリン]
        PressAndRelease(_keyboard.wKey); // 魔導士の行へ

        PressAndRelease(_keyboard.enterKey); // 魔導士を開く → スライムは閉じる

        Assert.AreSame(_ally1, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character);
    }

    // 特殊パラメータを持つキャラを開いた後に閉じても、カーソルは押したキャラの上に残る
    [Test]
    public void 特殊パラメータを持つキャラを閉じてもカーソルは押したキャラの上に残る()
    {
        GiveSpecialParameters(_ally1, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey); // 魔導士の行へ
        PressAndRelease(_keyboard.enterKey); // 開く

        PressAndRelease(_keyboard.enterKey); // 閉じる

        Assert.AreEqual(1, _system.CursorIndex.CurrentValue);
    }

    // 特殊パラメータの行から上のキャラの行へ戻って閉じると、カーソルはそのキャラの行の上に残る
    [Test]
    public void 特殊パラメータの行から戻ってキャラを閉じるとカーソルはキャラの上に残る()
    {
        GiveSpecialParameters(_ally1, CreateSpecialParameter("ボルテージ"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey); // 魔導士の行へ
        PressAndRelease(_keyboard.enterKey); // 開く → [勇者, 魔導士, ボルテージ, スライム, ゴブリン]
        PressAndRelease(_keyboard.sKey); // ボルテージの行へ
        PressAndRelease(_keyboard.wKey); // 魔導士の行へ

        PressAndRelease(_keyboard.enterKey); // 閉じる

        Assert.AreSame(_ally1, _system.Rows.CurrentValue[_system.CursorIndex.CurrentValue].Character);
    }

    void GiveSpecialParameters(CharacterStatus character, params SpecialParameterDataAsset[] parameters)
    {
        character.SpecialParameters = parameters.ToList();
    }

    SpecialParameterDataAsset CreateSpecialParameter(string name)
    {
        var asset = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        asset.Name = name;
        asset.InitialValue = 0;
        asset.MaxValue = 5;
        asset.Description = name + "の説明";
        _created.Add(asset);
        return asset;
    }

    void Apply(CharacterStatus target, StatusEffectDataAsset effect)
    {
        Assert.IsTrue(_statusEffectManager.TryApply(target.Id, effect), "事前条件として効果が付与できていないとこのテストの意味がないため");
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

    BuffDataAsset CreateBuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    PlayerDataAsset CreatePlayerData(string name)
    {
        var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        asset.Name = name;
        asset.Speed = 10f;
        asset.HP = 100;
        EnsureId(asset);
        _created.Add(asset);
        return asset;
    }

    EnemyDataAsset CreateEnemyData(string name)
    {
        var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        asset.Name = name;
        asset.Speed = 10f;
        asset.HP = 100;
        EnsureId(asset);
        _created.Add(asset);
        return asset;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
