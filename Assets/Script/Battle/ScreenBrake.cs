using UnityEngine;

public class ScreenBrake : MonoBehaviour
{
    Sprite brakeSprite;
    void Start()
    {
        GameObject ddObj = GameObject.Find("DontDestroy");
        DontDestroy dd = ddObj.GetComponent<DontDestroy>();

        brakeSprite = dd.sprite;

        
    }

}
