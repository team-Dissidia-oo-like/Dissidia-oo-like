using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine.AddressableAssets;
using UnityEngine;

public class CharacterDatabase
{
    readonly Subject<List<PlayerDataAsset>> _playerDataAssets = new();
    readonly Subject<List<EnemyDataAsset>> _enemyDataAssets = new();

    public Observable<List<PlayerDataAsset>> PlayerDataAsset => _playerDataAssets;
    public Observable<List<EnemyDataAsset>> EnemyDataAsset => _enemyDataAssets;

    public async UniTask LoadPlayerDataAssetsAsync()
    {
        IList<PlayerDataAsset> players = await Addressables.LoadAssetsAsync<PlayerDataAsset>("Player", callback: null).Task.AsUniTask();
        _playerDataAssets.OnNext(players.ToList());
    }

    public async UniTask<List<EnemyDataAsset>> LoadMissionEnemyDataAssetsAsync(string key)
    {
        try
        {
            IList<EnemyDataAsset> enemys = await Addressables.LoadAssetsAsync<EnemyDataAsset>(key, callback: null).Task.AsUniTask();
            return enemys.ToList();
        }
        catch
        {
            UnityEngine.Debug.LogError($"{key}というタグは存在しません");
            return null;
        }
    }
}
