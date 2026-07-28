using UnityEngine;

public class MissionSelectElement : IEditMenuElement
{
    public MissionSelectElement(MissionDataAsset missionDataAsset)
    {
        _myMissionData = missionDataAsset;
    }
    MissionDataAsset _myMissionData = new();
    public void Confirmed()
    {
        
    }
}
