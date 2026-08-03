using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine.AddressableAssets;
using UnityEngine;
using VContainer.Unity;
using System.Threading;
using System;

public class CharacterDatabase : IAsyncStartable, IDisposable
{
    readonly ReactiveProperty<bool> _isLoadedPlayers = new(false);
    public ReadOnlyReactiveProperty<bool> IsLoadedPlayers => _isLoadedPlayers;
    public List<PlayerDataAsset> PlayerDataAssets {get; private set;}

    readonly ReactiveProperty<bool> _isLoadedEnemies = new(false);
    public ReadOnlyReactiveProperty<bool> IsLoadedEnemies => _isLoadedEnemies;
    public List<EnemyDataAsset> EnemyDataAssets {get; private set;}

    string _currentEnemyKey;

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var players = await Addressables.LoadAssetsAsync<PlayerDataAsset>("Player", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        PlayerDataAssets = players.ToList();
        _isLoadedPlayers.Value = true;
    }

    public async UniTask<List<EnemyDataAsset>> LoadMissionEnemyDataAssetsAsync(string key)//missionとdfficultyが確定した瞬間に発火する（予定）
    {
        if(_currentEnemyKey == key && EnemyDataAssets != null) return EnemyDataAssets;

        try
        {
            _isLoadedEnemies.Value = false;

            IList<EnemyDataAsset> enemies = await Addressables.LoadAssetsAsync<EnemyDataAsset>(key, callback: null).Task.AsUniTask();
            EnemyDataAssets = enemies.ToList();
            _currentEnemyKey = key;
            _isLoadedEnemies.Value = true;
            return EnemyDataAssets;
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError($"{key}というタグは存在しません : {ex}");
            _isLoadedEnemies.Value = false;
            return null;
        }
    }
    public void Dispose()
    {
        _isLoadedPlayers.Dispose();
        _isLoadedEnemies.Dispose();
    }
}
