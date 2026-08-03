using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine.AddressableAssets;
using UnityEngine;
using VContainer.Unity;
using System.Threading;

public class CharacterDatabase : IAsyncStartable
{
    public List<PlayerDataAsset> PlayerDataAssets {get; private set;}
    public List<EnemyDataAsset> EnemyDataAssets {get; private set;}

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var players = await Addressables.LoadAssetsAsync<PlayerDataAsset>("Player", callback: null).Task.AsUniTask();
        PlayerDataAssets = players.ToList();
    }

    public async UniTask<List<EnemyDataAsset>> LoadMissionEnemyDataAssetsAsync(string key)//missionとdfficultyが確定した瞬間に発火する（予定）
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
