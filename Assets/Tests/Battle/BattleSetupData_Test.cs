using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// BattleSetupDataはEdit画面から戦闘シーンへ引き継ぐデータ(出撃メンバーと選択されたミッション)の入れ物。
// メンバーはSet()、ミッションはSetMission()と別々の窓口で設定されるため、
// 片方の設定がもう片方を巻き込んで消さないことが重要な観点になる。
public class BattleSetupData_Test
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

    // 生成直後はメンバーが空リスト(nullではない)で、ミッションは未設定(null)になっている
    [Test]
    public void Constructor_初期状態はメンバーが空リストでミッションは未設定()
    {
        var setupData = new BattleSetupData();

        Assert.IsNotNull(setupData.Players);
        Assert.IsNotNull(setupData.Enemies);
        Assert.AreEqual(0, setupData.Players.Count);
        Assert.AreEqual(0, setupData.Enemies.Count);
        Assert.IsNull(setupData.Mission);
    }

    // Setで渡した味方/敵のリストがそのまま保持される
    [Test]
    public void Set_渡したメンバーがそのまま保持される()
    {
        var setupData = new BattleSetupData();
        var players = CreatePlayerPairs(2);
        var enemies = CreateEnemyPairs(3);

        setupData.Set(players, enemies);

        CollectionAssert.AreEqual(players, setupData.Players);
        CollectionAssert.AreEqual(enemies, setupData.Enemies);
    }

    // Setを2回呼ぶと、前回のメンバーは残らず最新の内容で置き換わる
    [Test]
    public void Set_二回呼ぶと最新のメンバーで置き換わる()
    {
        var setupData = new BattleSetupData();
        setupData.Set(CreatePlayerPairs(3), CreateEnemyPairs(3));

        var players = CreatePlayerPairs(1);
        var enemies = CreateEnemyPairs(1);
        setupData.Set(players, enemies);

        Assert.AreEqual(1, setupData.Players.Count);
        Assert.AreEqual(1, setupData.Enemies.Count);
        CollectionAssert.AreEqual(players, setupData.Players);
        CollectionAssert.AreEqual(enemies, setupData.Enemies);
    }

    // 空のメンバー(境界値)を渡した場合もそのまま保持される
    [Test]
    public void Set_空のリストを渡しても保持される()
    {
        var setupData = new BattleSetupData();
        setupData.Set(CreatePlayerPairs(2), CreateEnemyPairs(2));

        setupData.Set(new List<PlayerDataPositionPair>(), new List<EnemyDataPositionPair>());

        Assert.AreEqual(0, setupData.Players.Count);
        Assert.AreEqual(0, setupData.Enemies.Count);
    }

    // SetMissionで渡したミッションが保持される
    [Test]
    public void SetMission_渡したミッションが保持される()
    {
        var setupData = new BattleSetupData();
        var mission = CreateMission("ゴブリン討伐");

        setupData.SetMission(mission);

        Assert.AreSame(mission, setupData.Mission);
    }

    // SetMissionを2回呼ぶと最新のミッションで上書きされる
    [Test]
    public void SetMission_二回呼ぶと最新のミッションで上書きされる()
    {
        var setupData = new BattleSetupData();
        setupData.SetMission(CreateMission("1つ目"));

        var mission = CreateMission("2つ目");
        setupData.SetMission(mission);

        Assert.AreSame(mission, setupData.Mission);
    }

    // nullを渡せばミッションを未設定へ戻せる
    [Test]
    public void SetMission_nullを渡すと未設定に戻る()
    {
        var setupData = new BattleSetupData();
        setupData.SetMission(CreateMission("ゴブリン討伐"));

        setupData.SetMission(null);

        Assert.IsNull(setupData.Mission);
    }

    // メンバーとミッションは別々の窓口で設定されるため、SetMissionの後にSetを呼んでもミッションは消えない
    [Test]
    public void Set_SetMissionで設定したミッションを消さない()
    {
        var setupData = new BattleSetupData();
        var mission = CreateMission("ゴブリン討伐");
        setupData.SetMission(mission);

        setupData.Set(CreatePlayerPairs(1), CreateEnemyPairs(1));

        Assert.AreSame(mission, setupData.Mission);
    }

    // 逆順(Setの後にSetMission)でもメンバーは消えない
    [Test]
    public void SetMission_Setで設定したメンバーを消さない()
    {
        var setupData = new BattleSetupData();
        var players = CreatePlayerPairs(2);
        var enemies = CreateEnemyPairs(2);
        setupData.Set(players, enemies);

        setupData.SetMission(CreateMission("ゴブリン討伐"));

        CollectionAssert.AreEqual(players, setupData.Players);
        CollectionAssert.AreEqual(enemies, setupData.Enemies);
    }

    List<PlayerDataPositionPair> CreatePlayerPairs(int count)
    {
        var pairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < count; i++)
        {
            var playerAsset = Spawn(ScriptableObject.CreateInstance<PlayerDataAsset>());
            playerAsset.Name = $"Player{i}";
            pairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }
        return pairs;
    }

    List<EnemyDataPositionPair> CreateEnemyPairs(int count)
    {
        var pairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < count; i++)
        {
            var enemyAsset = Spawn(ScriptableObject.CreateInstance<EnemyDataAsset>());
            enemyAsset.Name = $"Enemy{i}";
            pairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }
        return pairs;
    }

    MissionDataAsset CreateMission(string name)
    {
        var mission = Spawn(ScriptableObject.CreateInstance<MissionDataAsset>());
        mission.Name = name;
        return mission;
    }

    T Spawn<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
