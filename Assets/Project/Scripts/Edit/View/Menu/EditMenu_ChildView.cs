using UnityEngine;

public abstract class EditMenu_ChildView : MonoBehaviour
{
    public abstract void Setup(IEditMenuElement element);

    public virtual void SetSelected(bool isSelected)
    {
        // 選択中ハイライト等の共通処理。必要な派生クラスでoverrideする
    }
}
