using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using VContainer;

public class EditMemberManager
{
    readonly ReactiveProperty<List<PlayerDataAsset>> _players = new();
    public ReadOnlyReactiveProperty<List<PlayerDataAsset>> Players => _players;

    readonly ReactiveProperty<List<EnemyDataAsset>> _enemies = new();
    public ReadOnlyReactiveProperty<List<EnemyDataAsset>> Enemies => _enemies;

    readonly ReactiveProperty<List<PlayerDataAsset>> _playerDatabase = new();
    public ReadOnlyReactiveProperty<List<PlayerDataAsset>> PlayerDatabase => _playerDatabase;

    readonly ReactiveProperty<List<EnemyDataAsset>> _enemyDatabase = new();
    public ReadOnlyReactiveProperty<List<EnemyDataAsset>> EnemyDatabase => _enemyDatabase;
    readonly CompositeDisposable _disposables = new();

    [Inject]
    public async UniTask EditInitialize(CharacterDatabase characterDatabase)
    {
        _playerDatabase.Value = await characterDatabase.PlayerDataAsset.FirstAsync();
        _enemyDatabase.Value = await characterDatabase.EnemyDataAsset.FirstAsync();
    }
}
