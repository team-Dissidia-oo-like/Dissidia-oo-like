using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

//CharacterSelect画面の「今編集中の枠」判定(グレーアウト=_isAlreadySelected)と、
//キャラクター決定時の枠の割り当て結果を、Home画面の自軍枠(_instanceIndex=1〜3)の操作経由で検証する(ticket-396)
[TestFixture]
public class EditMenuManager_CharacterSelect_Test
{
    MissionDataAsset _missionDataAsset;
    EnemyDataAsset _enemyDataAsset;
    PlayerDataAsset _playerA;
    PlayerDataAsset _playerB;
    PlayerDataAsset _playerC;
    PlayerDataAsset _playerD;

    EditMenuManager _editMenuManager;

    [SetUp]
    public void Setup()
    {
        _enemyDataAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        _missionDataAsset = ScriptableObject.CreateInstance<MissionDataAsset>();
        _missionDataAsset.Name = "TestMission";
        _missionDataAsset.DifficultyEnemyPairs = new List<DifficultyEnemyPair>
        {
            new DifficultyEnemyPair { difficulty = Difficulty.Normal, enemies = new List<EnemyDataAsset> { _enemyDataAsset } }
        };

        _playerA = CreatePlayer("A");
        _playerB = CreatePlayer("B");
        _playerC = CreatePlayer("C");
        _playerD = CreatePlayer("D");

        var characterDatabase = CreateLoadedCharacterDatabase(new List<PlayerDataAsset> { _playerA, _playerB, _playerC, _playerD });
        _editMenuManager = new EditMenuManager(
            missionDatabase: CreateLoadedMissionDatabase(new List<MissionDataAsset> { _missionDataAsset }),
            characterDatabase: characterDatabase,
            editMemberManager: new EditMemberManager(characterDatabase),
            battleSetupData: new BattleSetupData());

        NavigateToHome();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object obj in new Object[] { _missionDataAsset, _enemyDataAsset, _playerA, _playerB, _playerC, _playerD })
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
    }

    // ---- CharacterSelect画面を開いたときの _isAlreadySelected ----

    //全枠が埋まっているとき、今開いている枠に入っているキャラクターはグレーアウトされない(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 全枠埋まり_開いた枠のキャラクターは選べる(int openFrame)
    {
        FillAllFrames();
        PlayerDataAsset ownPlayer = PlayerOfFrame(openFrame);

        OpenFrame(openFrame);

        Assert.IsFalse(GetCharacterElement(ownPlayer)._isAlreadySelected);
    }

    //全枠が埋まっているとき、今開いている枠以外の自軍枠に入っているキャラクターはグレーアウトされる(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 全枠埋まり_他の枠のキャラクターはグレーアウトされる(int openFrame)
    {
        FillAllFrames();
        List<PlayerDataAsset> otherPlayers = new[] { 1, 2, 3 }.Where(f => f != openFrame).Select(PlayerOfFrame).ToList();

        OpenFrame(openFrame);

        foreach (PlayerDataAsset other in otherPlayers)
        {
            Assert.IsTrue(GetCharacterElement(other)._isAlreadySelected, $"{other.name}は他の枠に入っているためグレーアウトされるべき");
        }
    }

    //全枠が埋まっているとき、どの枠にも入っていないキャラクターはグレーアウトされない(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 全枠埋まり_どの枠にも入っていないキャラクターは選べる(int openFrame)
    {
        FillAllFrames();

        OpenFrame(openFrame);

        Assert.IsFalse(GetCharacterElement(_playerD)._isAlreadySelected);
    }

    //今開いている枠が空のとき、他の枠に入っているキャラクターはグレーアウトされる(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 開いた枠が空_他の枠のキャラクターはグレーアウトされる(int openFrame)
    {
        var assigned = FillFramesExcept(openFrame);

        OpenFrame(openFrame);

        foreach (PlayerDataAsset other in assigned)
        {
            Assert.IsTrue(GetCharacterElement(other)._isAlreadySelected, $"{other.name}は他の枠に入っているためグレーアウトされるべき");
        }
    }

    //今開いている枠が空のとき、どの枠にも入っていないキャラクターはグレーアウトされない(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 開いた枠が空_どの枠にも入っていないキャラクターは選べる(int openFrame)
    {
        var assigned = FillFramesExcept(openFrame);
        List<PlayerDataAsset> unassigned = AllPlayers().Except(assigned).ToList();

        OpenFrame(openFrame);

        foreach (PlayerDataAsset player in unassigned)
        {
            Assert.IsFalse(GetCharacterElement(player)._isAlreadySelected, $"{player.name}はどの枠にも入っていないため選べるべき");
        }
    }

    //全枠が空のとき、どの枠を開いてもすべてのキャラクターが選べる
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 全枠空_すべてのキャラクターが選べる(int openFrame)
    {
        OpenFrame(openFrame);

        foreach (PlayerDataAsset player in AllPlayers())
        {
            Assert.IsFalse(GetCharacterElement(player)._isAlreadySelected, $"{player.name}は選べるべき");
        }
    }

    //CharacterSelect画面のBack要素はグレーアウトされない
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Back要素はグレーアウトされない(int openFrame)
    {
        FillAllFrames();

        OpenFrame(openFrame);

        Assert.IsFalse(GetBackElement()._isAlreadySelected);
    }

    //再現した誤動作: 枠1=A・枠2=Bで枠1を開くと、Aは選べてBはグレーアウトされる
    [Test]
    public void 枠1にA枠2にBで枠1を開くとAは選べBはグレーアウトされる()
    {
        AssignToFrame(1, _playerA);
        AssignToFrame(2, _playerB);

        OpenFrame(1);

        Assert.IsFalse(GetCharacterElement(_playerA)._isAlreadySelected, "Aは今開いている枠のキャラクターなので選べるべき");
        Assert.IsTrue(GetCharacterElement(_playerB)._isAlreadySelected, "Bは他の枠のキャラクターなのでグレーアウトされるべき");
    }

    //別の枠を開き直すと、判定は直前に開いた枠ではなく新しく開いた枠を基準にやり直される
    [Test]
    public void 枠1を開いて戻った後に枠3を開くと枠3を基準に判定される()
    {
        FillAllFrames();
        OpenFrame(1);
        GetBackElement().Confirmed();

        OpenFrame(3);

        Assert.IsFalse(GetCharacterElement(_playerC)._isAlreadySelected, "枠3のCは選べるべき");
        Assert.IsTrue(GetCharacterElement(_playerA)._isAlreadySelected, "枠1のAはグレーアウトされるべき");
    }

    // ---- CharacterSelect画面でキャラクターを決定したときの枠の割り当て ----

    //今開いている枠に入っているキャラクターを決定すると、その枠の割り当てが解除され空になる(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 開いた枠のキャラクターを決定するとその枠が空になる(int openFrame)
    {
        FillAllFrames();
        PlayerDataAsset ownPlayer = PlayerOfFrame(openFrame);

        OpenFrame(openFrame);
        GetCharacterElement(ownPlayer).Confirmed();

        Assert.IsNull(GetFrame(openFrame)._playerDataAsset);
    }

    //今開いている枠のキャラクターを決定して外しても、他の枠の割り当ては変わらない(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 開いた枠のキャラクターを決定しても他の枠は変わらない(int openFrame)
    {
        FillAllFrames();
        PlayerDataAsset ownPlayer = PlayerOfFrame(openFrame);

        OpenFrame(openFrame);
        GetCharacterElement(ownPlayer).Confirmed();

        foreach (int frame in new[] { 1, 2, 3 }.Where(f => f != openFrame))
        {
            Assert.AreSame(PlayerOfFrame(frame), GetFrame(frame)._playerDataAsset, $"枠{frame}の割り当てが変わってはいけない");
        }
    }

    //再現した誤動作: 枠1〜3=A・B・Cで枠3を開いてCを決定すると、枠3が空になる(Cを外せる)
    [Test]
    public void 枠1から3がABCで枠3を開きCを決定すると枠3が空になる()
    {
        FillAllFrames();

        OpenFrame(3);
        GetCharacterElement(_playerC).Confirmed();

        Assert.IsNull(GetFrame(3)._playerDataAsset);
    }

    //どの枠にも入っていないキャラクターを決定すると、今開いている枠のキャラクターが置き換わる(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void どの枠にも入っていないキャラクターを決定すると開いた枠が置き換わる(int openFrame)
    {
        FillAllFrames();

        OpenFrame(openFrame);
        GetCharacterElement(_playerD).Confirmed();

        Assert.AreSame(_playerD, GetFrame(openFrame)._playerDataAsset);
    }

    //今開いている枠が空のとき、どの枠にも入っていないキャラクターを決定するとその枠に入る(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 開いた枠が空でどの枠にも入っていないキャラクターを決定するとその枠に入る(int openFrame)
    {
        FillFramesExcept(openFrame);

        OpenFrame(openFrame);
        GetCharacterElement(_playerD).Confirmed();

        Assert.AreSame(_playerD, GetFrame(openFrame)._playerDataAsset);
    }

    //他の枠に入っているキャラクター(グレーアウト)を決定しても、どの枠の割り当ても変わらない(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 他の枠のキャラクターを決定しても割り当ては変わらない(int openFrame)
    {
        FillAllFrames();
        int otherFrame = openFrame == 1 ? 2 : 1;

        OpenFrame(openFrame);
        GetCharacterElement(PlayerOfFrame(otherFrame)).Confirmed();

        foreach (int frame in new[] { 1, 2, 3 })
        {
            Assert.AreSame(PlayerOfFrame(frame), GetFrame(frame)._playerDataAsset, $"枠{frame}の割り当てが変わってはいけない");
        }
    }

    //再現した誤動作: 枠1=A・枠2=Bで枠1を開いてBを決定しても、同じキャラクターが2枠に入らない
    [Test]
    public void 枠1にA枠2にBで枠1を開きBを決定しても同じキャラクターが2枠に入らない()
    {
        AssignToFrame(1, _playerA);
        AssignToFrame(2, _playerB);

        OpenFrame(1);
        GetCharacterElement(_playerB).Confirmed();

        Assert.AreSame(_playerA, GetFrame(1)._playerDataAsset, "枠1はAのまま変わらないべき");
        Assert.AreSame(_playerB, GetFrame(2)._playerDataAsset, "枠2はBのまま変わらないべき");
    }

    //開いている枠が空のとき、他の枠のキャラクター(グレーアウト)を決定しても空の枠には入らない(枠1〜3のどれでも同じ)
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void 開いた枠が空で他の枠のキャラクターを決定しても空の枠には入らない(int openFrame)
    {
        var assigned = FillFramesExcept(openFrame);

        OpenFrame(openFrame);
        GetCharacterElement(assigned[0]).Confirmed();

        Assert.IsNull(GetFrame(openFrame)._playerDataAsset);
    }

    //置き換えで枠から外れたキャラクターは、その後別の枠を開いたときに選べる状態に戻っている
    [Test]
    public void 置き換えで外れたキャラクターは別の枠を開くと選べる()
    {
        FillAllFrames();
        OpenFrame(1);
        GetCharacterElement(_playerD).Confirmed();//枠1をA→Dに置き換える

        OpenFrame(2);

        Assert.IsFalse(GetCharacterElement(_playerA)._isAlreadySelected, "どの枠からも外れたAは選べるべき");
        Assert.IsTrue(GetCharacterElement(_playerD)._isAlreadySelected, "枠1に入ったDはグレーアウトされるべき");
    }

    // ---- ヘルパー ----

    IEnumerable<PlayerDataAsset> AllPlayers() => new[] { _playerA, _playerB, _playerC, _playerD };

    //FillAllFrames/FillFramesExceptで枠に入れるキャラクター(枠1=A、枠2=B、枠3=C)
    PlayerDataAsset PlayerOfFrame(int frame) => frame switch
    {
        1 => _playerA,
        2 => _playerB,
        3 => _playerC,
        _ => throw new System.ArgumentOutOfRangeException(nameof(frame))
    };

    void FillAllFrames()
    {
        AssignToFrame(1, _playerA);
        AssignToFrame(2, _playerB);
        AssignToFrame(3, _playerC);
    }

    //指定した枠だけ空のまま、残りの枠に規定のキャラクターを入れ、入れたキャラクターを返す
    List<PlayerDataAsset> FillFramesExcept(int emptyFrame)
    {
        var assigned = new List<PlayerDataAsset>();
        foreach (int frame in new[] { 1, 2, 3 }.Where(f => f != emptyFrame))
        {
            AssignToFrame(frame, PlayerOfFrame(frame));
            assigned.Add(PlayerOfFrame(frame));
        }
        return assigned;
    }

    //空の枠に、まだどの枠にも入っていないキャラクターを画面操作(枠の決定→キャラクターの決定)で入れる
    void AssignToFrame(int frame, PlayerDataAsset player)
    {
        Assert.IsNull(GetFrame(frame)._playerDataAsset, "前提: 割り当て先の枠は空であること");
        OpenFrame(frame);
        GetCharacterElement(player).Confirmed();
        Assert.AreSame(player, GetFrame(frame)._playerDataAsset, "前提: 画面操作で枠にキャラクターを入れられること");
    }

    void OpenFrame(int frame)
    {
        GetFrame(frame).Confirmed();
        Assert.AreEqual(EditMenuType.CharacterSelect, _editMenuManager.SetupData.CurrentValue.MenuType, "前提: CharacterSelect画面が開くこと");
    }

    HomeElement GetFrame(int frame)
        => _editMenuManager.HomeElements.CurrentValue.Single(element =>
            element._editMenuElementType == EditMenuElementType.CharacterFrame && element._instanceIndex == frame);

    CharacterSelectElement GetCharacterElement(PlayerDataAsset player)
        => _editMenuManager.CharacterSelectElements.CurrentValue.Single(element =>
            element._editMenuElementType == EditMenuElementType.Character && element._playerData == player);

    CharacterSelectElement GetBackElement()
        => _editMenuManager.CharacterSelectElements.CurrentValue.Single(element => element._editMenuElementType == EditMenuElementType.Back);

    void NavigateToHome()
    {
        _editMenuManager.MissionSelectElements.CurrentValue[0].Confirmed();
        _editMenuManager.DifficultySelectElements.CurrentValue
            .First(element => element._difficulty == Difficulty.Normal)
            .Confirmed();
    }

    static PlayerDataAsset CreatePlayer(string name)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.name = name;
        return player;
    }

    //MissionDatabase/CharacterDatabaseはAddressablesの非同期ロードを経て初めて中身が埋まる設計のため、
    //単体テストではロード完了後の状態をリフレクションで直接再現する
    static MissionDatabase CreateLoadedMissionDatabase(List<MissionDataAsset> missions)
    {
        var missionDatabase = new MissionDatabase();

        var isLoadedField = typeof(MissionDatabase).GetField("_isLoadedMissions", BindingFlags.NonPublic | BindingFlags.Instance);
        var isLoaded = (ReactiveProperty<bool>)isLoadedField.GetValue(missionDatabase);
        isLoaded.Value = true;

        typeof(MissionDatabase).GetProperty(nameof(MissionDatabase.Missions)).SetValue(missionDatabase, missions);

        return missionDatabase;
    }

    //PlayerDataAssetsを先に入れてからロード完了フラグを立てる(EditMemberManagerがフラグ購読時にPlayerDataAssetsを読むため)
    static CharacterDatabase CreateLoadedCharacterDatabase(List<PlayerDataAsset> players)
    {
        var characterDatabase = new CharacterDatabase();

        typeof(CharacterDatabase).GetProperty(nameof(CharacterDatabase.PlayerDataAssets)).SetValue(characterDatabase, players);

        var isLoadedField = typeof(CharacterDatabase).GetField("_isLoadedPlayers", BindingFlags.NonPublic | BindingFlags.Instance);
        var isLoaded = (ReactiveProperty<bool>)isLoadedField.GetValue(characterDatabase);
        isLoaded.Value = true;

        return characterDatabase;
    }
}
