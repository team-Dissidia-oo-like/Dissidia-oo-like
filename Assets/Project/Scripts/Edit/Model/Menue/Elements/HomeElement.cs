using System.Collections.Generic;
using R3;
using UnityEngine;

public class HomeElement : IEditMenuElement
{
    readonly Subject<HomeElement> _onConfirmed = new();
    public Observable<HomeElement> OnConfirmedFromHome => _onConfirmed;
    public HomeElement(EditMenuElementType editMenuElementType, int index, EnemyDataAsset enemyDataAssets = null)
    {
        _editMenuElementType = editMenuElementType;
        _instanceIndex = index;
        _menuType = EditMenuType.Home;
        if(enemyDataAssets != null)
        {
            _enemyDataAssets = enemyDataAssets;
        }
    }
    public EditMenuElementType _editMenuElementType {get;}
    public EnemyDataAsset _enemyDataAssets = null;
    public EditMenuType _menuType {get;}
    public int _instanceIndex {get;}
    public void Confirmed()
    {
        _onConfirmed.OnNext(this);
    }
}
