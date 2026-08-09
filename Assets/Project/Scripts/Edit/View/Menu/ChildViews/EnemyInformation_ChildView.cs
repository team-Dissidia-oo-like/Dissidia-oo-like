using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class EnemyInformation_ChildView : EditMenu_ChildView
{
    [SerializeField] Image _iconImage;
    [SerializeField] TMP_Text _informationText;

    public override void Setup(IEditMenuElement element)
    {
        var enemyInformationElement = element as EnemyInformationElement;
        if (enemyInformationElement == null || enemyInformationElement._enemyDataAsset == null)
        {
            Debug.LogError($"EnemyInformation_ChildViewへのSetupが不正です: {element.GetType()}");
            return;
        }

        _iconImage.sprite = enemyInformationElement._enemyDataAsset.Icon;
        _informationText.text = enemyInformationElement._enemyDataAsset._informationText;
    }
}
