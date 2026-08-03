using System.Collections.Generic;
using R3;
using UnityEngine;

public class HomeElement : IEditMenuElement
{
    readonly Subject<HomeElement> _onConfirmed = new();
    public Observable<HomeElement> OnConfirmedFromHome => _onConfirmed;
    public HomeElement(EditMenuElementType editMenuElementType, int index, PlayerDataAsset playerDataAsset = null, EnemyDataAsset enemyDataAsset = null)
    {
        _editMenuElementType = editMenuElementType;
        _instanceIndex = index;
        _menuType = EditMenuType.Home;
        if(enemyDataAsset != null) _enemyDataAsset = enemyDataAsset;
        if(playerDataAsset != null) _playerDataAsset = playerDataAsset;
    }
    public EditMenuElementType _editMenuElementType {get;}
    public EnemyDataAsset _enemyDataAsset = null;
    public PlayerDataAsset _playerDataAsset = null;
    public EditMenuType _menuType {get;}
    public int _instanceIndex {get;}
    public void Confirmed()
    {
        _onConfirmed.OnNext(this);
    }
}
