using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using R3;
using VContainer;

public class EditMemberManager
{
    public EditMemberManager(EditMenuManager editMenuManager)
    {
        editMenuManager.MenuElements.Subscribe(menuElements =>
        {
            SetPlayers(menuElements.homeElements);
        });
    }
    readonly ReactiveProperty<List<PlayerDataAsset>> _players = new();
    public ReadOnlyReactiveProperty<List<PlayerDataAsset>> Players => _players;

    readonly ReactiveProperty<List<EnemyDataAsset>> _enemies = new();
    public ReadOnlyReactiveProperty<List<EnemyDataAsset>> Enemies => _enemies;

    readonly ReactiveProperty<List<PlayerDataAsset>> _playerDatabase = new();
    public ReadOnlyReactiveProperty<List<PlayerDataAsset>> PlayerDatabase => _playerDatabase;

    readonly ReactiveProperty<List<EnemyDataAsset>> _enemyDatabase = new();
    public ReadOnlyReactiveProperty<List<EnemyDataAsset>> EnemyDatabase => _enemyDatabase;

    [Inject]
    public async UniTask EditMemberInitialize(CharacterDatabase characterDatabase)
    {
        _playerDatabase.Value = await characterDatabase.PlayerDataAsset.FirstAsync();
    }

    public async UniTask SetEnemiesAsync(CharacterDatabase characterDatabase, string key)
    {
        _enemyDatabase.Value = await characterDatabase.LoadMissionEnemyDataAssetsAsync(key);
    }

    void SetPlayers(List<HomeElement> homeElements)
    {
        List<HomeElement> filteredHomeElements = homeElements.FindAll(elements => elements._editMenuElementType == EditMenuElementType.CharacterFream);
            List<PlayerDataAsset> playerDataAssets = new List<PlayerDataAsset>();
            foreach(HomeElement filteredHomeElement in filteredHomeElements)
            {
                playerDataAssets.Add(filteredHomeElement._playerDataAsset);
            }
            _players.Value = playerDataAssets;
    }
}
