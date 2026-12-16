using System.Collections.Generic;
using System.Diagnostics;
using R3;
using VContainer;

public class EditMemberManager
{
    public EditMemberManager(CharacterDatabase characterDatabase)
    {
        characterDatabase.IsLoadedPlayers.Subscribe(isLoaded =>
        {
            if(isLoaded) _playerDatabase.Value = characterDatabase.PlayerDataAssets;
        });
    }
    readonly ReactiveProperty<List<PlayerDataPositionPair>> _playerMembers = new(new List<PlayerDataPositionPair>());
    public ReadOnlyReactiveProperty<List<PlayerDataPositionPair>> PlayerMembers => _playerMembers;

    readonly ReactiveProperty<List<EnemyDataPositionPair>> _enemyMembers = new();
    public ReadOnlyReactiveProperty<List<EnemyDataPositionPair>> EnemyMembers => _enemyMembers;

    readonly ReactiveProperty<List<PlayerDataAsset>> _playerDatabase = new(new List<PlayerDataAsset>());
    public ReadOnlyReactiveProperty<List<PlayerDataAsset>> PlayerDatabase => _playerDatabase;

    //EditMenuManagerがHomeElementsの変化を検知するたびに呼び出す。
    //HomeElementsの持ち主はEditMenuManagerであり、EditMemberManagerが逆に購読すると循環依存になるため能動的な通知の形を取っている。
    public void RecalculateMembers(List<HomeElement> homeElements)
    {
        SetPlayerMembers(homeElements);
        SetEnemyMembers(homeElements);
    }

    // HomeElement._instanceIndexはHome画面のカーソル移動用の通し番号(Back=0, CharacterFrame=1〜3, EnemyFrame=4〜)であり、
    // チーム内で0始まりの並び順を前提とするBattle側のPartyIndexとは意味が異なる。そのままpositionへ転用すると
    // Battle側のパーティ枠アイコン/敵ID表示/ターン進行がズレるため、フィルタ後のリストの並び順で0始まりに振り直す(ticket-171)。
    void SetPlayerMembers(List<HomeElement> homeElements)
    {
        List<HomeElement> filteredHomeElements = homeElements.FindAll(elements => elements._editMenuElementType == EditMenuElementType.CharacterFrame);
        List<PlayerDataPositionPair> playerDataPositionPairs = new List<PlayerDataPositionPair>();
        int position = 0;
        foreach(HomeElement filteredHomeElement in filteredHomeElements)
        {
            playerDataPositionPairs.Add(new PlayerDataPositionPair(filteredHomeElement._playerDataAsset, position));
            position++;
        }
        _playerMembers.Value = playerDataPositionPairs;
    }
    // 出撃する味方の一覧を返す。Home画面の枠のうちキャラクターが選ばれていない空の枠(_playerDataがnull)を外し、
    // 残りをpositionで0始まりに詰め直す(並び順は元のまま)。PlayerMembers自体は枠のまま変えない
    // (CharacterSelect画面のグレーアウト判定が、枠の並びと件数に依存しているため)
    public List<PlayerDataPositionPair> CreateSortiePlayerMembers()
    {
        var sortieMembers = new List<PlayerDataPositionPair>();
        foreach (PlayerDataPositionPair member in _playerMembers.Value)
        {
            if (member._playerData == null) continue;
            sortieMembers.Add(new PlayerDataPositionPair(member._playerData, sortieMembers.Count));
        }
        return sortieMembers;
    }

    void SetEnemyMembers(List<HomeElement> homeElements)
    {
        List<HomeElement> filterdHomeElements = homeElements.FindAll(elements => elements._editMenuElementType == EditMenuElementType.EnemyFrame);
        List<EnemyDataPositionPair> enemyDataPositionPairs = new List<EnemyDataPositionPair>();
        int position = 0;
        foreach(HomeElement filterdHomeElement in filterdHomeElements)
        {
            enemyDataPositionPairs.Add(new EnemyDataPositionPair(filterdHomeElement._enemyDataAsset, position));
            position++;
        }
        _enemyMembers.Value = enemyDataPositionPairs;
    }
}
public struct PlayerDataPositionPair
{
    public PlayerDataPositionPair(PlayerDataAsset playerDataAsset, int position)
    {
        _playerData = playerDataAsset;
        _position = position;
    }
    public PlayerDataAsset _playerData;
    public int _position;
}
public struct EnemyDataPositionPair
{
    public EnemyDataPositionPair(EnemyDataAsset enemyDataAsset, int position)
    {
        _enemyData = enemyDataAsset;
        _position = position;
    }
    public EnemyDataAsset _enemyData;
    public int _position;
}
