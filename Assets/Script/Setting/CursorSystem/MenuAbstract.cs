using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public abstract class MenuAbstract : MonoBehaviour
{
    Image image;
    public Sprite onImage;
    void Start()
    {
        image = gameObject.GetComponent<Image>();
        image.sprite = onImage;
    }
    public abstract void Select();//決定ボタンを押したときの処理
}
