using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "MissionData", menuName = "Scriptable Objects/MissionDataAsset")]
public class MissionDataAsset : ScriptableObject
{
    [SerializeField, ReadOnly] string id;
    public string Id => id;
    public string Name;
    public string BattleSceneName;
    public List<DifficultyEnemyPair> DifficultyEnemyPairs = new();
    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = Guid.NewGuid().ToString();
        }
    }
}
public enum Difficulty
{
    None,
    Normal,
    Hard
}
[Serializable]
public struct DifficultyEnemyPair
{
    public Difficulty difficulty;
    public List<EnemyDataAsset> enemies;
}