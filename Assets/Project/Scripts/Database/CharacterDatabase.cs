using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine.AddressableAssets;

public class CharacterDatabase
{
    readonly Subject<List<PlayerDataAsset>> _playerDataAssets;
    readonly Subject<List<EnemyDataAsset>> _enemyDataAssets;

    public Observable<List<PlayerDataAsset>> PlayerDataAsset => _playerDataAssets;
    public Observable<List<EnemyDataAsset>> EnemyDataAsset => _enemyDataAssets;

    public async UniTask LoadPlayerDataAssetsAsync()
    {
        IList<PlayerDataAsset> players = await Addressables.LoadAssetsAsync<PlayerDataAsset>("Player", callback: null).Task.AsUniTask();
        _playerDataAssets.OnNext(players.ToList());
    }
    public async UniTask LoadEnemyDataAssetsAsync()
    {
        IList<EnemyDataAsset> enemys = await Addressables.LoadAssetsAsync<EnemyDataAsset>("Enemy", callback: null).Task.AsUniTask();
        _enemyDataAssets.OnNext(enemys.ToList());
    }
    public async UniTask InitializeAsync()
    {
        await UniTask.WhenAll(
            LoadPlayerDataAssetsAsync(),
            LoadEnemyDataAssetsAsync()
        );
    }
}
