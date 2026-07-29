using R3;
using UnityEngine;

public class MissionSelectElement : IEditMenuElement
{
    readonly Subject<MissionDataAsset> _onConfirmed = new();
    public Observable<MissionDataAsset> OnConfirmedAsObservable() => _onConfirmed;
    public MissionSelectElement(MissionDataAsset missionDataAsset)
    {
        _myMissionData = missionDataAsset;
    }
    MissionDataAsset _myMissionData;
    
    public EditMenuElementType editMenuElementType {get;}
    public void Confirmed()
    {
        _onConfirmed.OnNext(_myMissionData);
    }

    
}
