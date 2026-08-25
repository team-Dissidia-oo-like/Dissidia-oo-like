using UnityEngine;
using UnityEngine.UI;

// ターン順ストリップの1ノード。アイコン表示と、Turn_ParentViewから操作される拡大縮小/フェード用の参照を公開する。
public class TurnNode_ChildView : MonoBehaviour
{
    [SerializeField] Image _iconImage;

    public RectTransform RectTransform => (RectTransform)transform;
    public Image Icon => _iconImage;

    public void Setup(TurnNode node)
    {
        _iconImage.sprite = node.Actor.Icon;
    }
}
