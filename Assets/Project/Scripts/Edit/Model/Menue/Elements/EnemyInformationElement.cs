using R3;
using UnityEngine;

public class EnemyInformationElement : IEditMenuElement
{
    readonly Subject<EnemyInformationElement> _onConfirmed = new();
    public Observable<EnemyInformationElement> OnConfirmedFromEnemyInformation => _onConfirmed;
    public EnemyInformationElement(EditMenuElementType editMenuElementType, int index, EnemyDataAsset enemyDataAsset = null)
    {
        _editMenuElementType = editMenuElementType;
        _instanceIndex = index;
        _menuType = EditMenuType.EnemyInformation;
        if(enemyDataAsset != null) _enemyDataAsset = enemyDataAsset;
    }
    public EditMenuElementType _editMenuElementType {get;}
    public EditMenuType _menuType {get;}
    public int _instanceIndex {get;}
    public EnemyDataAsset _enemyDataAsset = null;
    public void Confirmed() => _onConfirmed.OnNext(this);
}
