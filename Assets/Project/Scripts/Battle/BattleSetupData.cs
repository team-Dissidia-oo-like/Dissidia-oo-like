using System.Collections.Generic;

public class BattleSetupData
{
    public List<PlayerDataPositionPair> Players { get; private set; } = new();
    public List<EnemyDataPositionPair> Enemies { get; private set; } = new();

    // Edit画面で選択されたミッション。戦闘シーン側でクエスト名の表示に使う。
    // Set()は既存の呼び出し箇所が多いためシグネチャを変えず、ミッションは別途SetMission()で渡す
    public MissionDataAsset Mission { get; private set; }

    public void Set(List<PlayerDataPositionPair> players, List<EnemyDataPositionPair> enemies)
    {
        Players = players;
        Enemies = enemies;
    }

    public void SetMission(MissionDataAsset mission)
    {
        Mission = mission;
    }
}
