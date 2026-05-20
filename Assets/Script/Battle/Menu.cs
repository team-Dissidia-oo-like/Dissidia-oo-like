using UnityEngine;
using UnityEngine.UI;

public abstract class Menu : MonoBehaviour
{
    Image image;
    [SerializeField] Sprite onSprite , offSprite;

    void Start() => image = gameObject.GetComponent<Image>();
    public void OnImage() => image.sprite = onSprite;
    public void OffImage() => image.sprite = offSprite;
    public abstract Awaitable Select(int target = 0);//awaitableにする
}
