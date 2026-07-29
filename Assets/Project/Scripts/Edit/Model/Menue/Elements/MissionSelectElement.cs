using R3;
using UnityEngine;

public class MissionSelectElement : IEditMenuElement
{
    readonly Subject<MissionSelectElement> _onConfirmed = new();
    public Observable<MissionSelectElement> OnConfirmedFromMissionSelect => _onConfirmed;
    public MissionSelectElement(MissionDataAsset missionDataAsset, EditMenuElementType editMenuElementType)
    {
        _missionData = missionDataAsset;
        _editMenuElementType = editMenuElementType;
    }
    public MissionDataAsset _missionData {get;}
    public EditMenuElementType _editMenuElementType {get;}
    public void Confirmed()
    {
        _onConfirmed.OnNext(this);
    }

    
}
