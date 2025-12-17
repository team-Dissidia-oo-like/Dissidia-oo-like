using UnityEngine;

public class DontDestroy : MonoBehaviour
{
    public string[] member = {"","",""};
    public Sprite sprite;
    void Start()
    {
        DontDestroyOnLoad (this);
    }
}
