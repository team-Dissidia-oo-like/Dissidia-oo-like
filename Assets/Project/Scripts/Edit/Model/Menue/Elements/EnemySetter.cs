using System.Collections.Generic;
using R3;
using UnityEngine;

public class EnemySetter
{
    readonly ReactiveProperty<List<EnemyDataAsset>> _enemyDataAssets = new();
    public ReadOnlyReactiveProperty<List<EnemyDataAsset>> EnemyDataAssets => _enemyDataAssets;
}
