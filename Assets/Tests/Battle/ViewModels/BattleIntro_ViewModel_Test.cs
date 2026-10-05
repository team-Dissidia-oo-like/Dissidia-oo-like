using System.Collections.Generic;
using NUnit.Framework;
using R3;
using UnityEngine;

// BattleIntro_ViewModelは、配置すべき味方/敵の人数とクエスト名を構築時に確定させ、
// 完了通知(NotifyIntroFinished)・完了状態(IsIntroFinished)をBattleIntroStateへそのまま中継する薄いViewModel。
// 人数はBattleMemberManagerのCharactersをTeamで数えた結果、クエスト名はBattleSetupData.Missionから引く。
public class BattleIntro_ViewModel_Test
{
    List<Object> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // 味方/敵の人数がTeamごとに数え分けられる
    [Test]
    public void Constructor_味方と敵の人数をTeamごとに数える()
    {
        var viewModel = CreateViewModel(allyCount: 3, enemyCount: 2);

        Assert.AreEqual(3, viewModel.AllyCount);
        Assert.AreEqual(2, viewModel.EnemyCount);
    }

    // 味方が0人(境界値)の場合もAllyCountは0になり、敵の人数には影響しない
    [Test]
    public void Constructor_味方が0人ならAllyCountは0になる()
    {
        var viewModel = CreateViewModel(allyCount: 0, enemyCount: 2);

        Assert.AreEqual(0, viewModel.AllyCount);
        Assert.AreEqual(2, viewModel.EnemyCount);
    }

    // 敵が0体(境界値)の場合もEnemyCountは0になり、味方の人数には影響しない
    [Test]
    public void Constructor_敵が0体ならEnemyCountは0になる()
    {
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 0);

        Assert.AreEqual(1, viewModel.AllyCount);
        Assert.AreEqual(0, viewModel.EnemyCount);
    }

    // 味方1人・敵1体(最小構成)でもそれぞれ1として数えられる
    [Test]
    public void Constructor_味方1人敵1体なら双方1になる()
    {
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 1);

        Assert.AreEqual(1, viewModel.AllyCount);
        Assert.AreEqual(1, viewModel.EnemyCount);
    }

    // ミッションが設定されていれば、そのミッション名がQuestNameになる
    [Test]
    public void Constructor_ミッションが設定されていればその名前がQuestNameになる()
    {
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 1, questName: "ゴブリン討伐");

        Assert.AreEqual("ゴブリン討伐", viewModel.QuestName);
    }

    // Edit画面を経由せず戦闘シーン単体でPlayした場合など、ミッションが未設定ならQuestNameは空文字になる
    [Test]
    public void Constructor_ミッション未設定ならQuestNameは空文字になる()
    {
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 1, mission: null);

        Assert.AreEqual(string.Empty, viewModel.QuestName);
    }

    // ミッションはあるがNameが未設定(null)の場合、QuestNameは「空」とみなせる値になる
    // (QuestName_Viewはstring.IsNullOrEmptyで判定するため、nullでも空文字でも非表示に倒れる)
    [Test]
    public void Constructor_ミッション名が未設定ならQuestNameは空とみなせる値になる()
    {
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 1, questName: null);

        Assert.IsTrue(string.IsNullOrEmpty(viewModel.QuestName));
    }

    // 構築直後は演出未完了(IsIntroFinishedがfalse)である
    [Test]
    public void Constructor_直後はIsIntroFinishedがfalse()
    {
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 1);

        Assert.IsFalse(viewModel.IsIntroFinished.CurrentValue);
    }

    // NotifyIntroFinishedを呼ぶと、渡したBattleIntroState側の完了状態もtrueになる(中継していること)
    [Test]
    public void NotifyIntroFinished_BattleIntroStateへ完了が中継される()
    {
        var introState = new BattleIntroState();
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 1, introState: introState);

        viewModel.NotifyIntroFinished();

        Assert.IsTrue(introState.IsFinished.CurrentValue);
        Assert.IsTrue(viewModel.IsIntroFinished.CurrentValue);
    }

    // ViewModelを経由せずBattleIntroState側で完了した場合も、IsIntroFinished経由で観測できる(パススルーであること)
    [Test]
    public void IsIntroFinished_BattleIntroState側の完了も観測できる()
    {
        var introState = new BattleIntroState();
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 1, introState: introState);

        introState.NotifyFinished();

        Assert.IsTrue(viewModel.IsIntroFinished.CurrentValue);
    }

    // NotifyIntroFinishedが二重に呼ばれても完了状態はtrueのままで、購読者への通知は1回だけになる
    [Test]
    public void NotifyIntroFinished_二回呼んでも購読者への通知は1回だけ()
    {
        var viewModel = CreateViewModel(allyCount: 1, enemyCount: 1);
        var received = new List<bool>();
        using var subscription = viewModel.IsIntroFinished.Subscribe(value => received.Add(value));

        viewModel.NotifyIntroFinished();
        viewModel.NotifyIntroFinished();

        Assert.IsTrue(viewModel.IsIntroFinished.CurrentValue);
        CollectionAssert.AreEqual(new[] { false, true }, received); // 購読直後(false) → 完了通知(true)のみ
    }

    BattleIntro_ViewModel CreateViewModel(int allyCount, int enemyCount, BattleIntroState introState = null)
    {
        return CreateViewModel(allyCount, enemyCount, CreateMission("クエスト"), introState);
    }

    BattleIntro_ViewModel CreateViewModel(int allyCount, int enemyCount, string questName, BattleIntroState introState = null)
    {
        return CreateViewModel(allyCount, enemyCount, CreateMission(questName), introState);
    }

    BattleIntro_ViewModel CreateViewModel(int allyCount, int enemyCount, MissionDataAsset mission, BattleIntroState introState = null)
    {
        var battleSetupData = CreateBattleSetupData(allyCount, enemyCount);
        battleSetupData.SetMission(mission);

        return new BattleIntro_ViewModel(new BattleMemberManager(battleSetupData), introState ?? new BattleIntroState(), battleSetupData);
    }

    MissionDataAsset CreateMission(string questName)
    {
        var mission = Spawn(ScriptableObject.CreateInstance<MissionDataAsset>());
        mission.Name = questName;
        return mission;
    }

    BattleSetupData CreateBattleSetupData(int allyCount, int enemyCount)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < allyCount; i++)
        {
            var playerAsset = Spawn(ScriptableObject.CreateInstance<PlayerDataAsset>());
            playerAsset.Name = $"Player{i}";
            playerPairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = Spawn(ScriptableObject.CreateInstance<EnemyDataAsset>());
            enemyAsset.Name = $"Enemy{i}";
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        return battleSetupData;
    }

    T Spawn<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
