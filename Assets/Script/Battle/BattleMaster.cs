using UnityEngine;

public class BattleMaster : MonoBehaviour
{
    public static BattleMaster Instance {get; private set;}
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
