using UnityEngine;

public class PutAbilitylist : MonoBehaviour
{
    public static PutAbilitylist Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public GameObject abilityListObj;

}
