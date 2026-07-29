using R3;
using UnityEngine;

public class MissionSelectElement : IEditMenuElement
{
    readonly Subject<MissionDataAsset> _onConfirmed = new();
    public Observable<MissionDataAsset> OnConfirmedFromMissionSelect => _onConfirmed;
    public MissionSelectElement(MissionDataAsset missionDataAsset, EditMenuElementType editMenuElementType)
    {
        _myMissionData = missionDataAsset;
        _editMenuElementType = editMenuElementType;
    }
    MissionDataAsset _myMissionData;

    public EditMenuElementType _editMenuElementType {get;}
    public void Confirmed()
    {
        _onConfirmed.OnNext(_myMissionData);
    }

    
}
