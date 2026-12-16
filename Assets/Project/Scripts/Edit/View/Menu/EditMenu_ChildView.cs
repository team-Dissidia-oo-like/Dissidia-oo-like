using UnityEngine;
using UnityEngine.UI;

public abstract class EditMenu_ChildView : MonoBehaviour
{
    [SerializeField] Image _image;
    [SerializeField] Sprite _onImage;
    [SerializeField] Sprite _offImage;

    public abstract void Setup(IEditMenuElement element);

    public virtual void SetSelected(bool isSelected)
    {
        _image.sprite = isSelected ? _onImage : _offImage;
    }

    public virtual void SetScrollDirection(int direction) {}
}
