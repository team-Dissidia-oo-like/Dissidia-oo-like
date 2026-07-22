using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;

public class EnemySetter
{
    public EnemySetter(EditMemberManager editMemberManager)
    {
        editMemberManager.EnemyDatabase.Subscribe(enemies =>
        {
            //enemies.Select()
        });
    }
    readonly ReactiveProperty<List<EnemyDataAsset>> _enemyDataAssets = new();
    public ReadOnlyReactiveProperty<List<EnemyDataAsset>> EnemyDataAssets => _enemyDataAssets;


}
