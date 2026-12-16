using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Edit画面の効果音まわり(通知・EditSoundTrigger)のテストの土台。実際の入力とメニューを組み立てる(ticket-416)。
// ミッション1件・難易度はNormalにだけ敵1体・キャラクター4体。
public abstract class EditSoundTestFixture : InputTestFixture
{
    protected Keyboard _keyboard;
    protected EditInput _editInput;
    protected EditMenuManager _editMenuManager;
    protected EditCursorSystem _editCursorSystem;
    protected List<PlayerDataAsset> _players;

    List<Object> _created;

    public override void Setup()
    {
        base.Setup();

        _created = new List<Object>();
        _keyboard = InputSystem.AddDevice<Keyboard>();
        _editInput = new EditInput();

        var mission = Create<MissionDataAsset>();
        mission.DifficultyEnemyPairs = new List<DifficultyEnemyPair>
        {
            new DifficultyEnemyPair { difficulty = Difficulty.Normal, enemies = new List<EnemyDataAsset> { Create<EnemyDataAsset>() } }
        };
        _players = Enumerable.Range(0, 4).Select(_ => Create<PlayerDataAsset>()).ToList();

        _editMenuManager = new EditMenuManager(
            missionDatabase: CreateLoadedMissionDatabase(new List<MissionDataAsset> { mission }),
            editMemberManager: new EditMemberManager(CreateLoadedCharacterDatabase(_players)),
            battleSetupData: new BattleSetupData());
        _editCursorSystem = new EditCursorSystem(_editInput, _editMenuManager);
    }

    public override void TearDown()
    {
        _editInput?.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        base.TearDown();
    }

    protected void Tap(ButtonControl key)
    {
        Press(key);
        Release(key);
    }

    protected void GoToDifficultySelect() => _editMenuManager.MissionSelectElements.CurrentValue[0].Confirmed();

    protected void GoToHome()
    {
        GoToDifficultySelect();
        _editMenuManager.DifficultySelectElements.CurrentValue.First(e => e._difficulty == Difficulty.Normal).Confirmed();
    }

    // 自軍枠(1〜3)を決定してキャラクター選択画面を開く
    protected void OpenFrame(int frame) =>
        _editMenuManager.HomeElements.CurrentValue
            .Single(e => e._editMenuElementType == EditMenuElementType.CharacterFrame && e._instanceIndex == frame).Confirmed();

    protected void AssignToFrame(int frame, PlayerDataAsset player)
    {
        OpenFrame(frame);
        CharacterElement(player).Confirmed();
    }

    protected HomeElement HomeElementOf(EditMenuElementType type) =>
        _editMenuManager.HomeElements.CurrentValue.First(e => e._editMenuElementType == type);

    protected CharacterSelectElement CharacterElement(PlayerDataAsset player) =>
        _editMenuManager.CharacterSelectElements.CurrentValue.Single(e => e._playerData == player);

    protected CharacterSelectElement CharacterSelectBack() =>
        _editMenuManager.CharacterSelectElements.CurrentValue.Single(e => e._editMenuElementType == EditMenuElementType.Back);

    protected EnemyInformationElement EnemyInformationOf(EditMenuElementType type) =>
        _editMenuManager.EnemyInformationElements.CurrentValue.Single(e => e._editMenuElementType == type);

    T Create<T>() where T : ScriptableObject
    {
        var asset = ScriptableObject.CreateInstance<T>();
        _created.Add(asset);
        return asset;
    }

    // MissionDatabase/CharacterDatabaseはAddressablesの非同期ロードで中身が埋まるため、ロード完了後の状態をリフレクションで再現する
    static MissionDatabase CreateLoadedMissionDatabase(List<MissionDataAsset> missions)
    {
        var database = new MissionDatabase();
        typeof(MissionDatabase).GetProperty(nameof(MissionDatabase.Missions)).SetValue(database, missions);
        var field = typeof(MissionDatabase).GetField("_isLoadedMissions", BindingFlags.NonPublic | BindingFlags.Instance);
        ((ReactiveProperty<bool>)field.GetValue(database)).Value = true;
        return database;
    }

    static CharacterDatabase CreateLoadedCharacterDatabase(List<PlayerDataAsset> players)
    {
        var database = new CharacterDatabase();
        typeof(CharacterDatabase).GetProperty(nameof(CharacterDatabase.PlayerDataAssets)).SetValue(database, players);
        var field = typeof(CharacterDatabase).GetField("_isLoadedPlayers", BindingFlags.NonPublic | BindingFlags.Instance);
        ((ReactiveProperty<bool>)field.GetValue(database)).Value = true;
        return database;
    }
}
