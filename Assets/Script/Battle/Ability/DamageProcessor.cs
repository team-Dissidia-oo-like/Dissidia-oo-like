using UnityEngine;

public class DamageProcessor : MonoBehaviour
{
    public static DamageProcessor Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    public int Damage(AbilityStatus abilityStatus, int memberId)
    {
        int ans = 0;

        

        return ans;
    }
}
