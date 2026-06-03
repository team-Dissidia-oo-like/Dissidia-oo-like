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

    GameObject casterObj, targetObj;
    public GameObject GetTarget() => targetObj;
    Charactor casterCharactor, targetCharactor;
    
    public void DoMemberAbility(AbilityStatus abilityStatus, int memberId, int target)
    {
        casterObj = Members.Instance.GetMembers()[memberId];
        CharactorInstance casterInstance = casterObj.GetComponent<CharactorInstance>();
        casterCharactor = casterInstance.GetCharactor();

        targetObj = Members.Instance.GetEnemies()[target];
        targetCharactor = targetObj.GetComponent<CharactorInstance>().GetCharactor();

        
        
        for(int i = 0; i < abilityStatus.GetAttackNum(); i++) { damages.Add(Damage(abilityStatus)); }
        StartCoroutine(DamageView.Instance.ShowAbilityName(abilityStatus));
        casterInstance.StartAnimation(abilityStatus.GetName());
    }
    public void DoEnemyAbility(AbilityStatus abilityStatus, int memberId, int target)
    {
        casterObj = Members.Instance.GetEnemies()[memberId];
        CharactorInstance casterInstance = casterObj.GetComponent<CharactorInstance>();
        casterCharactor = casterInstance.GetCharactor();

        targetObj = Members.Instance.GetMembers()[target];
        targetCharactor = targetObj.GetComponent<CharactorInstance>().GetCharactor();

        
        
        for(int i = 0; i < abilityStatus.GetAttackNum(); i++) { damages.Add(Damage(abilityStatus)); }
        StartCoroutine(DamageView.Instance.ShowAbilityName(abilityStatus));
        casterInstance.StartAnimation(abilityStatus.GetName());
    }
    (int, DamageResist) Damage(AbilityStatus abilityStatus)
        {
            float p_attack = casterCharactor.GetParameter().attack, e_defense = targetCharactor.GetParameter().defense;
            const float min = 27f , max = 37f;

            float elementMagnification = GetElementMagnification(abilityStatus.GetElement(), targetCharactor);
            DamageResist ans2 = Translation_Mag_to_DamageResist(elementMagnification);

            float random_A_Num = Random.Range(min,max) , random_D_Num = Random.Range(min*8,max*8);
            float baseN = (p_attack*p_attack*p_attack) / random_A_Num + random_A_Num;
            float damage = ((baseN * abilityStatus.GetMag()) * ((random_D_Num-e_defense)/random_D_Num)) * elementMagnification;

            int ans1 = Mathf.FloorToInt(damage + 0.5f);

            return (ans1, ans2);
        }
}
