using System.Collections.Generic;
using UnityEngine;

public class AbilityView : MonoBehaviour
{
    public static AbilityView Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    List<GameObject> abilityPanels = new List<GameObject>();
    
    async Awaitable PutAbilityLists(Dictionary<AbilityController.listPos , List<GameObject>> abilityLists)
    {
        
    }
}
