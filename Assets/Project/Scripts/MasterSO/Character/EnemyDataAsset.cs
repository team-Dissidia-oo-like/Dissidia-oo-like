using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "EnemyData", menuName = "Scriptable Objects/EnemyDataAsset")]
public class EnemyDataAsset : CharacterDataAsset
{
    public string _informationText;
    public List<AbilityDataAsset> Abilities = new();
}
