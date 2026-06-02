using System.Collections.Generic;
using UnityEngine;

public class DamageProcessor : DamageModel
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

    List<(int, DamageResist)> damages = new List<(int, DamageResist)>();
    public List<(int, DamageResist)> GetDamages() => damages;

    GameObject playerObj, targetObj;
    public GameObject GetTarget() => targetObj;
    Charactor playerCharactor, targetCharactor;
    
    public void DoAbility(AbilityStatus abilityStatus, int memberId, int target)
    {
        playerObj = Members.Instance.GetMembers()[memberId];
        CharactorInstance playerInstance = playerObj.GetComponent<CharactorInstance>();
        playerCharactor = playerInstance.GetCharactor();

        targetObj = Members.Instance.GetEnemies()[target];
        targetCharactor = targetObj.GetComponent<CharactorInstance>().GetCharactor();

        float p_attack = playerCharactor.GetParameter().attack, e_defense = targetCharactor.GetParameter().defense;
        const float min = 27f , max = 37f;
        
        for(int i = 0; i < abilityStatus.GetAttackNum(); i++) { damages.Add(Damage()); }
        Debug.Log($"damages[0] = {damages[0].Item1}");
        StartCoroutine(DamageView.Instance.ShowAbilityName(abilityStatus));
        playerInstance.StartAnimation(abilityStatus.GetName());


        (int, DamageResist) Damage()
        {
            float elementMagnification = GetElementMagnification(abilityStatus.GetElement(), targetCharactor);
            DamageResist ans2 = Translation_Mag_to_DamageResist(elementMagnification);

            float random_A_Num = Random.Range(min,max) , random_D_Num = Random.Range(min*8,max*8);
            float baseN = (p_attack*p_attack*p_attack) / random_A_Num + random_A_Num;
            float damage = ((baseN * abilityStatus.GetMag()) * ((random_D_Num-e_defense)/random_D_Num)) * elementMagnification;

            int ans1 = Mathf.FloorToInt(damage + 0.5f);

            return (ans1, ans2);
        }
    }
}
