using R3;
using UnityEngine;

public class MissionSelectElement : IEditMenuElement
{
    readonly Subject<MissionSelectElement> _onConfirmed = new();
    public Observable<MissionSelectElement> OnConfirmedFromMissionSelect => _onConfirmed;
    public MissionSelectElement(MissionDataAsset missionDataAsset, int index, EditMenuElementType editMenuElementType)
    {
        _missionData = missionDataAsset;
        _editMenuElementType = editMenuElementType;
        _instanceIndex = index;
        _menuType = EditMenuType.MissionSelect;
    }
    public MissionDataAsset _missionData {get;}
    public EditMenuElementType _editMenuElementType {get;}
    public EditMenuType _menuType {get;}
    public int _instanceIndex {get;}
    public void Confirmed()
    {
        _onConfirmed.OnNext(this);
    }

    
}
