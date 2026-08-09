using UnityEngine;
using UnityEngine.UI;

public class MissionFrame_ChildView : EditMenu_ChildView
{
    [SerializeField] Text _nameText;

    public override void Setup(IEditMenuElement element)
    {
        var missionSelectElement = element as MissionSelectElement;
        if (missionSelectElement == null)
        {
            Debug.LogError($"MissionFrame_ChildViewにMissionSelectElement以外が渡されました: {element.GetType()}");
            return;
        }

        _nameText.text = missionSelectElement._missionData.Name;
    }
}
