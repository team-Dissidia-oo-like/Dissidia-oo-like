using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// StatusInspect_ViewModel(確認画面の行を表示用の値へ写してViewへ渡す)を検証する(ticket-274)。
// 仕様(Spec-Documents システム/バフ・デバフ確認.md):
// - キャラの行: キャラのアイコンと名前。敵は名前の後ろにA/B/Cを付ける
// - 効果の行: 頭上と同じアイコン(StatusEffectDisplay_ViewModelの写し方)・効果名・説明文(効果アセットに手書きした文面そのまま)
// - StatusInspectCursorSystemのRows/カーソルをそのまま写す
[TestFixture]
public class StatusInspect_ViewModel_Test : InputTestFixture
{
    Keyboard _keyboard;
    List<Object> _created;

    Sprite _allyIcon;
    CharacterStatus _ally;
    CharacterStatus _enemyA;
    CharacterStatus _enemyB;
    CharacterStatus _enemyC;

    StatusEffectManager _statusEffectManager;
    BattleInput _battleInput;
    BattleMenuManager _battleMenuManager;
    BattleCursorSystem _battleCursorSystem;
    StatusInspectCursorSystem _cursorSystem;
    StatusEffectDisplay_ViewModel _displayViewModel;
    StatusInspect_ViewModel _viewModel;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _created = new List<Object>();

        _allyIcon = CreateSprite();
        var allyData = CreatePlayerData("勇者");
        allyData.Icon = _allyIcon;

        // 味方1体・敵3体(A,B,C)。BattleSetupDataへ渡す順とPartyIndexの順は揃えておく
        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(allyData, 0) },
            new List<EnemyDataPositionPair>
            {
                new EnemyDataPositionPair(CreateEnemyData("スライム"), 0),
                new EnemyDataPositionPair(CreateEnemyData("ゴブリン"), 1),
                new EnemyDataPositionPair(CreateEnemyData("ドラゴン"), 2),
            });
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        _statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);

        _ally = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).OrderBy(c => c.PartyIndex).ToList();
        _enemyA = enemies[0];
        _enemyB = enemies[1];
        _enemyC = enemies[2];

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        _ally.Abilities = new List<AbilityDataAsset> { ability };

        _battleMenuManager = new BattleMenuManager();
        _battleMenuManager.StartSelection(_ally, battleMemberManager.Characters);

        _battleInput = new BattleInput();
        _battleCursorSystem = new BattleCursorSystem(_battleInput, _battleMenuManager);
        _cursorSystem = new StatusInspectCursorSystem(_battleInput, _battleCursorSystem, battleMemberManager, _statusEffectManager);
        _displayViewModel = new StatusEffectDisplay_ViewModel(_statusEffectManager);
        _viewModel = new StatusInspect_ViewModel(_cursorSystem, _displayViewModel);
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

    // ---- 行・カーソルの中継 ----

    // 確認画面でない構築直後は、ViewModelの行も空
    [Test]
    public void 構築直後は行が空()
    {
        Assert.AreEqual(0, _viewModel.Rows.CurrentValue.Count);
    }

    // Dを押して確認画面になると、ViewModelの行の数はModel側の行の数と一致する
    [Test]
    public void Dを押すとModel側と同じ数の行になる()
    {
        Press(_keyboard.dKey);
        Assert.AreEqual(4, _cursorSystem.Rows.CurrentValue.Count, "事前条件としてModel側に行ができていないとこのテストの意味がないため");

        Assert.AreEqual(4, _viewModel.Rows.CurrentValue.Count);
    }

    // キャラを開いて効果の行が増えると、ViewModelの行も同じ数だけ増える
    [Test]
    public void キャラを開くとViewModelの行も増える()
    {
        Apply(_ally, CreateBuff("加速", "攻撃のたびに素早さが上がる"));
        Apply(_ally, CreateDebuff("毒", "手番の終わりにダメージを受ける"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(6, _viewModel.Rows.CurrentValue.Count);
    }

    // Dを離すと、ViewModelの行も空に戻る
    [Test]
    public void Dを離すと行が空に戻る()
    {
        Press(_keyboard.dKey);

        Release(_keyboard.dKey);

        Assert.AreEqual(0, _viewModel.Rows.CurrentValue.Count);
    }

    // カーソル位置はModel側のカーソル位置をそのまま中継する
    [Test]
    public void カーソル位置はModel側と一致する()
    {
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.sKey);
        Assert.AreEqual(2, _cursorSystem.CursorIndex.CurrentValue, "事前条件としてModel側のカーソルが動いていないとこのテストの意味がないため");

        Assert.AreEqual(2, _viewModel.CursorIndex.CurrentValue);
    }

    // キャラの行・効果の行の区別は、Model側の行の区別と一致する
    [Test]
    public void キャラの行か効果の行かはModel側と一致する()
    {
        Apply(_ally, CreateBuff("加速", "攻撃のたびに素早さが上がる"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey);

        CollectionAssert.AreEqual(
            _cursorSystem.Rows.CurrentValue.Select(r => r.IsCharacter),
            _viewModel.Rows.CurrentValue.Select(r => r.IsCharacter));
    }

    // 開いているかどうかは、Model側の行の開閉状態と一致する
    [Test]
    public void 開閉状態はModel側と一致する()
    {
        Apply(_ally, CreateBuff("加速", "攻撃のたびに素早さが上がる"));
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        PressAndRelease(_keyboard.sKey);
        PressAndRelease(_keyboard.enterKey); // 加速の説明文を開く

        CollectionAssert.AreEqual(
            _cursorSystem.Rows.CurrentValue.Select(r => r.IsExpanded),
            _viewModel.Rows.CurrentValue.Select(r => r.IsExpanded));
    }

    // ---- キャラの行 ----

    // 味方の行の名前は、キャラの名前そのまま(A/B/Cは付かない)
    [Test]
    public void 味方の行の名前はキャラの名前そのまま()
    {
        Press(_keyboard.dKey);

        Assert.AreEqual("勇者", _viewModel.Rows.CurrentValue[0].Name);
    }

    // 敵の行の名前は、キャラの名前で始まる
    [Test]
    public void 敵の行の名前はキャラの名前で始まる()
    {
        Press(_keyboard.dKey);

        StringAssert.StartsWith("スライム", _viewModel.Rows.CurrentValue[1].Name);
    }

    // 敵の行の名前は、名前の後ろに並び(PartyIndex)に応じたA/B/Cが付く
    [TestCase(0, "A")]
    [TestCase(1, "B")]
    [TestCase(2, "C")]
    public void 敵の行の名前の後ろにABCが付く(int partyIndex, string letter)
    {
        Press(_keyboard.dKey);

        var enemy = new[] { _enemyA, _enemyB, _enemyC }[partyIndex];
        var rowIndex = _cursorSystem.Rows.CurrentValue.ToList().FindIndex(r => r.IsCharacter && r.Character == enemy);
        Assert.GreaterOrEqual(rowIndex, 0, "事前条件として敵の行が並んでいないとこのテストの意味がないため");

        StringAssert.EndsWith(letter, _viewModel.Rows.CurrentValue[rowIndex].Name);
    }

    // キャラの行のアイコンは、そのキャラのアイコン画像
    [Test]
    public void キャラの行のアイコンはキャラのアイコン画像()
    {
        Press(_keyboard.dKey);

        Assert.AreSame(_allyIcon, _viewModel.Rows.CurrentValue[0].Icon);
    }

    // ---- 効果の行 ----

    // 効果の行の名前は、効果名
    [Test]
    public void 効果の行の名前は効果名()
    {
        Apply(_ally, CreateBuff("加速", "攻撃のたびに素早さが上がる"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual("加速", _viewModel.Rows.CurrentValue[1].Name);
    }

    // 効果の行の説明文は、効果アセットに手書きした文面そのまま
    [Test]
    public void 効果の行の説明文は効果アセットの文面そのまま()
    {
        Apply(_ally, CreateDebuff("毒", "手番の終わりに最大HPの1割のダメージを受ける。"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual("手番の終わりに最大HPの1割のダメージを受ける。", _viewModel.Rows.CurrentValue[1].Description);
    }

    // 効果の行のアイコン表示値は、頭上の列と同じ写し方(StatusEffectDisplay_ViewModel)で作った値と一致する
    [Test]
    public void 効果の行のアイコン表示値は頭上の列と同じ写し方の値()
    {
        Apply(_ally, CreateBuff("加速", "攻撃のたびに素早さが上がる"));
        var expected = _displayViewModel.ToIconData(_statusEffectManager.GetActiveEffects(_ally.Id)[0]);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(expected, _viewModel.Rows.CurrentValue[1].EffectIcon);
    }

    // 効果の行のアイコン表示値には、効果の枠(格)が写される
    [TestCase(EffectFrame.None)]
    [TestCase(EffectFrame.Silver)]
    [TestCase(EffectFrame.Gold)]
    public void 効果の行のアイコン表示値に枠が写される(EffectFrame frame)
    {
        var buff = CreateBuff("加速", "攻撃のたびに素早さが上がる");
        buff.Frame = frame;
        Apply(_ally, buff);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(frame, _viewModel.Rows.CurrentValue[1].EffectIcon.Frame);
    }

    // 効果の行のアイコン表示値には、その効果の残りターンが写される
    [Test]
    public void 効果の行のアイコン表示値に残りターンが写される()
    {
        var buff = CreateBuff("加速", "攻撃のたびに素早さが上がる");
        buff.DurationTurns = 4;
        Apply(_ally, buff);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(4, _viewModel.Rows.CurrentValue[1].EffectIcon.RemainingTurns);
    }

    // 効果の行が付与順に並ぶ(名前の並びが付与した順と一致する)
    [Test]
    public void 効果の行は付与順に並ぶ()
    {
        Apply(_ally, CreateBuff("加速", "a"));
        Apply(_ally, CreateDebuff("毒", "b"));
        Apply(_ally, CreateBuff("気合", "c"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        var rows = _viewModel.Rows.CurrentValue;
        CollectionAssert.AreEqual(new[] { "加速", "毒", "気合" }, new[] { rows[1].Name, rows[2].Name, rows[3].Name });
    }

    // ---- 特殊パラメータ(ボルテージ)の行(ticket-364) ----

    // 特殊パラメータの行は、キャラの行ではない(効果の行と同じ見た目で出す)
    [Test]
    public void 特殊パラメータの行はキャラの行ではない()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 0, 5, "説明") };
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsFalse(_viewModel.Rows.CurrentValue[1].IsCharacter);
    }

    // SpecialParameterManagerを渡さないとき、特殊パラメータの行の名前は「<名前> <初期値>/<最大値>」
    [Test]
    public void 管理を渡さないとき特殊パラメータの行の名前は名前と初期値と最大値()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 2, 10, "説明") };
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual("ボルテージ 2/10", _viewModel.Rows.CurrentValue[1].Name);
    }

    // SpecialParameterManagerを渡すと、特殊パラメータの行の名前は「<名前> <今の値>/<最大値>」
    [Test]
    public void 特殊パラメータの行の名前は名前と今の値と最大値()
    {
        var voltage = CreateSpecialParameter("ボルテージ", 0, 10, "説明");
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { voltage };
        var manager = new SpecialParameterManager();
        manager.Register(_ally.Id, voltage);
        manager.Increment(_ally.Id, voltage, 3);
        var viewModel = new StatusInspect_ViewModel(_cursorSystem, _displayViewModel, manager);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual("ボルテージ 3/10", viewModel.Rows.CurrentValue[1].Name);
    }

    // 今の値が最大値に達しているとき、特殊パラメータの行の名前は「<名前> <最大値>/<最大値>」
    [Test]
    public void 今の値が最大値のとき特殊パラメータの行の名前は最大値同士()
    {
        var voltage = CreateSpecialParameter("ボルテージ", 0, 5, "説明");
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { voltage };
        var manager = new SpecialParameterManager();
        manager.Register(_ally.Id, voltage);
        manager.Increment(_ally.Id, voltage, 5);
        var viewModel = new StatusInspect_ViewModel(_cursorSystem, _displayViewModel, manager);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual("ボルテージ 5/5", viewModel.Rows.CurrentValue[1].Name);
    }

    // SpecialParameterManagerを渡しても、そのキャラに特殊パラメータが登録されていなければ初期値を出す
    [Test]
    public void 管理に未登録の特殊パラメータは初期値を出す()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 1, 10, "説明") };
        var viewModel = new StatusInspect_ViewModel(_cursorSystem, _displayViewModel, new SpecialParameterManager());
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual("ボルテージ 1/10", viewModel.Rows.CurrentValue[1].Name);
    }

    // 特殊パラメータの行の説明文は、特殊パラメータのアセットに書いたDescriptionそのまま
    [Test]
    public void 特殊パラメータの行の説明文はアセットのDescriptionそのまま()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset>
        {
            CreateSpecialParameter("ボルテージ", 0, 5, "自身の行動が終わるたびに1上がる。"),
        };
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual("自身の行動が終わるたびに1上がる。", _viewModel.Rows.CurrentValue[1].Description);
    }

    // 特殊パラメータのアセットのDescriptionがnullのとき、行の説明文は空文字になる(表示側で「説明なし」を出せるように)
    [Test]
    public void 特殊パラメータのDescriptionがnullなら説明文は空文字()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 0, 5, null) };
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(string.Empty, _viewModel.Rows.CurrentValue[1].Description);
    }

    // SpecialParameterManagerを渡すと、特殊パラメータの行のアイコンの数字(残りターンの位置)には今の値が出る
    [Test]
    public void 特殊パラメータの行のアイコンの数字は今の値()
    {
        var voltage = CreateSpecialParameter("ボルテージ", 0, 10, "説明");
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { voltage };
        var manager = new SpecialParameterManager();
        manager.Register(_ally.Id, voltage);
        manager.Increment(_ally.Id, voltage, 4);
        var viewModel = new StatusInspect_ViewModel(_cursorSystem, _displayViewModel, manager);
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(4, viewModel.Rows.CurrentValue[1].EffectIcon.RemainingTurns);
    }

    // SpecialParameterManagerを渡さないとき、特殊パラメータの行のアイコンの数字には初期値が出る
    [Test]
    public void 管理を渡さないとき特殊パラメータの行のアイコンの数字は初期値()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 3, 10, "説明") };
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual(3, _viewModel.Rows.CurrentValue[1].EffectIcon.RemainingTurns);
    }

    // 特殊パラメータの行のアイコンの仮表示の文字は、特殊パラメータ名の1文字目
    [Test]
    public void 特殊パラメータの行のアイコンの文字は名前の1文字目()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 0, 5, "説明") };
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.AreEqual("ボ", _viewModel.Rows.CurrentValue[1].EffectIcon.PlaceholderLetter);
    }

    // 特殊パラメータの行のアイコンは、バフの地の色で出す
    [Test]
    public void 特殊パラメータの行のアイコンはバフの地の色()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 0, 5, "説明") };
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        Assert.IsTrue(_viewModel.Rows.CurrentValue[1].EffectIcon.IsBuff);
    }

    // 特殊パラメータの行の開閉状態は、Model側の特殊パラメータの行の開閉状態と一致する(Enterで説明文を開いたとき)
    [Test]
    public void 特殊パラメータの行の開閉状態はModel側と一致する()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 0, 5, "説明") };
        Press(_keyboard.dKey);
        PressAndRelease(_keyboard.enterKey); // 勇者を開く
        PressAndRelease(_keyboard.sKey);

        PressAndRelease(_keyboard.enterKey); // ボルテージの説明文を開く

        Assert.IsTrue(_viewModel.Rows.CurrentValue[1].IsExpanded);
    }

    // 特殊パラメータと効果の両方を持つキャラを開くと、ViewModelでも特殊パラメータの行が効果の行より上に並ぶ
    [Test]
    public void 特殊パラメータの行は効果の行より上に並ぶ()
    {
        _ally.SpecialParameters = new List<SpecialParameterDataAsset> { CreateSpecialParameter("ボルテージ", 0, 5, "説明") };
        Apply(_ally, CreateBuff("加速", "a"));
        Press(_keyboard.dKey);

        PressAndRelease(_keyboard.enterKey);

        var rows = _viewModel.Rows.CurrentValue;
        CollectionAssert.AreEqual(new[] { "ボルテージ 0/5", "加速" }, new[] { rows[1].Name, rows[2].Name });
    }

    SpecialParameterDataAsset CreateSpecialParameter(string name, int initialValue, int maxValue, string description)
    {
        var asset = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        asset.Name = name;
        asset.InitialValue = initialValue;
        asset.MaxValue = maxValue;
        asset.Description = description;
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

    BuffDataAsset CreateBuff(string name, string description)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.Description = description;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name, string description)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.Description = description;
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

    Sprite CreateSprite()
    {
        var texture = new Texture2D(1, 1);
        _created.Add(texture);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.zero);
        _created.Add(sprite);
        return sprite;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
