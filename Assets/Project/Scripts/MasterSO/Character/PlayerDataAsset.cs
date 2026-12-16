using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "PlayerData", menuName = "Scriptable Objects/PlayerDataAsset")]
public class PlayerDataAsset : CharacterDataAsset
{
    public List<AbilityDataAsset> Abilities = new();
}
