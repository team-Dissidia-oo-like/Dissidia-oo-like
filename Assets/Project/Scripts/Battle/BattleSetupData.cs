using System.Collections.Generic;

public class BattleSetupData
{
    public List<PlayerDataPositionPair> Players { get; private set; } = new();
    public List<EnemyDataPositionPair> Enemies { get; private set; } = new();

    public void Set(List<PlayerDataPositionPair> players, List<EnemyDataPositionPair> enemies)
    {
        Players = players;
        Enemies = enemies;
    }
}
