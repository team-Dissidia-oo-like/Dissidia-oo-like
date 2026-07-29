using System.Collections.Generic;
using R3;
using UnityEngine;

public class HomeElement : IEditMenuElement
{
    readonly Subject<HomeElement> _onConfirmed = new();
    public Observable<HomeElement> OnConfirmedFromHome => _onConfirmed;
    public HomeElement(EditMenuElementType editMenuElementType, EnemyDataAsset enemyDataAssets = null)
    {
        _editMenuElementType = editMenuElementType;
        if(enemyDataAssets != null)
        {
            _enemyDataAssets = enemyDataAssets;
        }
    }
    public EditMenuElementType _editMenuElementType {get;}
    public EnemyDataAsset _enemyDataAssets = null;
    public void Confirmed()
    {
        _onConfirmed.OnNext(this);
    }
}
