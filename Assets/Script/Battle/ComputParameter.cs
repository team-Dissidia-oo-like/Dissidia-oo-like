using UnityEngine;

public class ComputParameter : MonoBehaviour
{
    public static ComputParameter Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    

}
