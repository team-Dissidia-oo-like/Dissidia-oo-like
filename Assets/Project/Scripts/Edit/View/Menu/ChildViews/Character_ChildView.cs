using UnityEngine;
using UnityEngine.UI;

public class Character_ChildView : EditMenu_ChildView
{
    [SerializeField] Text _nameText;
    [SerializeField] Image _iconImage;
    [SerializeField] GameObject _emptySlotIndicator;

    public override void Setup(IEditMenuElement element)
    {
        var characterSelectElement = element as CharacterSelectElement;
        if (characterSelectElement == null)
        {
            Debug.LogError($"Character_ChildViewにCharacterSelectElement以外が渡されました: {element.GetType()}");
            return;
        }

        bool isEmpty = characterSelectElement._playerData == null;
        _emptySlotIndicator.SetActive(isEmpty);
        _nameText.gameObject.SetActive(!isEmpty);
        _iconImage.gameObject.SetActive(!isEmpty);

        if (!isEmpty)
        {
            _nameText.text = characterSelectElement._playerData.Name;
            _iconImage.sprite = characterSelectElement._playerData.Icon;
        }
    }
}
