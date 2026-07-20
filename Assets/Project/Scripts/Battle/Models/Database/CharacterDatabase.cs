using System.Collections.Generic;
using System.Diagnostics;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine.AddressableAssets;

public class CharacterDatabase
{
    readonly Subject<List<PlayerDataAsset>> _playerDataAssets;
    readonly Subject<List<EnemyDataAsset>> _enemyDataAssets;

    public Observable<List<PlayerDataAsset>> PlayerDataAsset => _playerDataAssets;
    public Observable<List<EnemyDataAsset>> EnemyDataAsset => _enemyDataAssets;

    async UniTask<IList<PlayerDataAsset>> LoadPlayerDataAssets()
    {
        IList<PlayerDataAsset> players = await Addressables.LoadAssetsAsync<PlayerDataAsset>("Player", callback: null).Task.AsUniTask();
        return players;
    }
    async UniTask<IList<EnemyDataAsset>> LoadEnemyDataAssets(string label)
    {
        IList<EnemyDataAsset> enemys = await Addressables.LoadAssetsAsync<EnemyDataAsset>(label, callback: null).Task.AsUniTask();
        return enemys;
    }
}
