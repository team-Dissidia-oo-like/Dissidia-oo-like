using UnityEngine;
using UnityEngine.UI;

public class EnemyFrame_ChildView : EditMenu_ChildView
{
    [SerializeField] Image _iconImage;

    public override void Setup(IEditMenuElement element)
    {
        var homeElement = element as HomeElement;
        if (homeElement == null || homeElement._enemyDataAsset == null)
        {
            Debug.LogError($"EnemyFrame_ChildViewへのSetupが不正です: {element.GetType()}");
            return;
        }

        _iconImage.sprite = homeElement._enemyDataAsset.Icon;
    }
}
