using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using VContainer;

public class BattleMemberManager
{
    List<PlayerDataAsset> _players = new List<PlayerDataAsset>();
    List<PlayerDataAsset> _playerDatabase = new List<PlayerDataAsset>();
    List<EnemyDataAsset> _enemies = new List<EnemyDataAsset>();
    List<EnemyDataAsset> _enemyDatabase = new List<EnemyDataAsset>();
    (List<PlayerDataAsset>, List<EnemyDataAsset>) _member = (new List<PlayerDataAsset>(), new List<EnemyDataAsset>());
    private readonly CompositeDisposable _disposables = new();

    [Inject]
    public async UniTask SelectInitialize(CharacterDatabase characterDatabase)
    {
        _playerDatabase = await characterDatabase.PlayerDataAsset.FirstAsync();
        _enemyDatabase = await characterDatabase.EnemyDataAsset.FirstAsync();
    }
    public void Dispose()
    {
        _disposables.Dispose();
    }
}
