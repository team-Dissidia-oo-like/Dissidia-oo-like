using UnityEngine;
using UnityEngine.UI;

public class Character_ChildView : EditMenu_ChildView
{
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
        _iconImage.gameObject.SetActive(!isEmpty);

        if (!isEmpty)
        {
            _iconImage.sprite = characterSelectElement._playerData.Icon;
            _iconImage.color = characterSelectElement._isAlreadySelected ? Color.gray : Color.white;
        }
    }
}
