using System.Collections.Generic;
using Unity.VisualScripting;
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
        
        damages = new List<(int, DamageResist)>();
        for(int i = 0; i < abilityStatus.GetAttackNum(); i++) { damages.Add(Damage(abilityStatus)); }
        StartCoroutine(DamageView.Instance.ShowAbilityName(abilityStatus));
        casterInstance.StartAnimation(abilityStatus);
    }
    public void DoEnemyAbility(AbilityStatus abilityStatus, int memberId)
    {
        casterObj = Members.Instance.GetEnemies()[memberId];
        CharactorInstance casterInstance = casterObj.GetComponent<CharactorInstance>();
        casterCharactor = casterInstance.GetCharactor();

        List<GameObject> members = Members.Instance.GetMembers();
        int target = Random.Range(0,members.Count);//とりあえず、ターゲットをランダムに決めてみる
        //targetの選択アルゴリズムを追加するなら、ここに書く
        targetObj = members[target];

        damages = new List<(int, DamageResist)>();
        Debug.Log("Start add damages");
        for(int i = 0; i < abilityStatus.GetAttackNum(); i++) { damages.Add(Damage(abilityStatus)); }
        Debug.Log("Clear add damages");
        StartCoroutine(DamageView.Instance.ShowAbilityName(abilityStatus));
        casterInstance.StartAnimation(abilityStatus);
    }
    (int, DamageResist) Damage(AbilityStatus abilityStatus)
        {
            targetCharactor = targetObj.GetComponent<CharactorInstance>().GetCharactor();
            float c_attack = casterCharactor.GetParameter().attack, t_defense = targetCharactor.GetParameter().defense;
            const float min = 27f , max = 37f;
            Debug.Log("Clear first stage");

            float elementMagnification = GetElementMagnification(abilityStatus.GetElement(), targetCharactor);
            
            Debug.Log($" elementMagnification:{elementMagnification}");
            DamageResist ans2 = Translation_Mag_to_DamageResist(elementMagnification);
            Debug.Log($"Clear second stage");

            float random_A_Num = Random.Range(min,max) , random_D_Num = Random.Range(min*8,max*8);
            float baseN = (c_attack*c_attack*c_attack) / random_A_Num + random_A_Num;
            float damage = ((baseN * abilityStatus.GetMag()) * ((random_D_Num-t_defense)/random_D_Num)) * elementMagnification;
            Debug.Log("Clear third stage");

            int ans1 = Mathf.FloorToInt(damage + 0.5f);

            return (ans1, ans2);
        }
}
