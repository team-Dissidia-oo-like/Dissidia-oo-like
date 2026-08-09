using UnityEngine;
using UnityEngine.UI;

public class CharacterFrame_ChildView : EditMenu_ChildView
{
    [SerializeField] Text _nameText;
    [SerializeField] Image _iconImage;
    [SerializeField] GameObject _emptySlotIndicator;

    public override void Setup(IEditMenuElement element)
    {
        var homeElement = element as HomeElement;
        if (homeElement == null)
        {
            Debug.LogError($"CharacterFrame_ChildViewにHomeElement以外が渡されました: {element.GetType()}");
            return;
        }

        bool isEmpty = homeElement._playerDataAsset == null;
        _emptySlotIndicator.SetActive(isEmpty);
        _nameText.gameObject.SetActive(!isEmpty);
        _iconImage.gameObject.SetActive(!isEmpty);

        if (!isEmpty)
        {
            _nameText.text = homeElement._playerDataAsset.Name;
            _iconImage.sprite = homeElement._playerDataAsset.Icon;
        }
    }
}
