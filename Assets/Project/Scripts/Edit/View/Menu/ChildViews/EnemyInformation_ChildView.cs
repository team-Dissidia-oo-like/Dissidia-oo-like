using UnityEngine;
using UnityEngine.UI;

public class EnemyInformation_ChildView : EditMenu_ChildView
{
    [SerializeField] Text _nameText;
    [SerializeField] Image _iconImage;
    [SerializeField] Text _statusText;

    public override void Setup(IEditMenuElement element)
    {
        var enemyInformationElement = element as EnemyInformationElement;
        if (enemyInformationElement == null || enemyInformationElement._enemyDataAsset == null)
        {
            Debug.LogError($"EnemyInformation_ChildViewへのSetupが不正です: {element.GetType()}");
            return;
        }

        var enemyData = enemyInformationElement._enemyDataAsset;
        _nameText.text = enemyData.Name;
        _iconImage.sprite = enemyData.Icon;
        _statusText.text = $"HP: {enemyData.HP}\n攻撃力: {enemyData.Attack}\n防御力: {enemyData.Defense}\n素早さ: {enemyData.Speed}";
    }
}
