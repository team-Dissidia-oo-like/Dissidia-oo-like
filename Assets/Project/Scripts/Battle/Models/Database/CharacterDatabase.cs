using System.Collections.Generic;
using R3;
using UnityEngine;

public class CharacterDatabase
{
    readonly Subject<List<PlayerDataAsset>> _playerDataAssets;
    readonly Subject<List<EnemyDataAsset>> _enemyDataAssets;
    readonly Subject<(List<PlayerDataAsset>, List<EnemyDataAsset>)> _allMemberDataAssets;
}
