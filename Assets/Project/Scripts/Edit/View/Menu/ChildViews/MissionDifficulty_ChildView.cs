using UnityEngine;
using UnityEngine.UI;

public class MissionDifficulty_ChildView : EditMenu_ChildView
{
    [SerializeField] Text _difficultyText;

    public override void Setup(IEditMenuElement element)
    {
        var difficultySelectElement = element as DifficultySelectElement;
        if (difficultySelectElement == null)
        {
            Debug.LogError($"MissionDifficulty_ChildViewにDifficultySelectElement以外が渡されました: {element.GetType()}");
            return;
        }

        _difficultyText.text = difficultySelectElement._difficulty.ToString();
    }
}
