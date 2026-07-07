using System.Collections.Generic;
using System.Linq;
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

    List<List<(int, DamageResist)>> damages = new List<List<(int, DamageResist)>>();
    public List<List<(int, DamageResist)>> GetDamages() => damages;

    GameObject casterObj, targetObj;
    public GameObject GetTarget() => targetObj;
    List<GameObject> targetObjects = new List<GameObject>();
    public List<GameObject> GetTargets() => targetObjects;
    Character casterCharacter, targetCharacter;
    
    public void DoMemberAbility(AbilityStatus abilityStatus, int memberId, int target)
    {
        casterObj = Members.Instance.GetMembers()[memberId];
        CharacterInstance casterInstance = casterObj.GetComponent<CharacterInstance>();
        casterCharacter = casterInstance.GetMyCharacter();

        targetObj = Members.Instance.GetEnemies()[target];
        damages = new List<List<(int, DamageResist)>>();

        switch (abilityStatus.GetRange())
        {
            case AbilityStatus.Range.Single:
                damages.Add(new List<(int, DamageResist)>());            
                for(int i = 0; i < abilityStatus.GetAttackNum(); i++) { damages[0].Add(Damage(abilityStatus)); }
            break;

            case AbilityStatus.Range.Whole:
                targetObjects = Members.Instance.GetEnemies();
                for(int i = 0; i < Members.Instance.GetEnemies().Count; i++)
                {
                    damages.Add(new List<(int, DamageResist)>());
                    for(int j = 0; j < abilityStatus.GetAttackNum(); j++) { damages[i].Add(Damage(abilityStatus)); }
                }
            break;

            case AbilityStatus.Range.Auxil:
            break;
        }
        
        StartCoroutine(DamageView.Instance.ShowAbilityName(abilityStatus));
        casterInstance.StartAnimation(abilityStatus);
    }
    public void DoEnemyAbility(AbilityStatus abilityStatus, int memberId)
    {
        casterObj = Members.Instance.GetEnemies()[memberId];
        CharacterInstance casterInstance = casterObj.GetComponent<CharacterInstance>();
        casterCharacter = casterInstance.GetMyCharacter();

        List<GameObject> members = Members.Instance.GetMembers().Where(n => n.GetComponent<CharacterInstance>().GetMyStatus() == Status.Normal).ToList();
        int target = Random.Range(0,members.Count);//とりあえず、ターゲットをランダムに決めてみる
        //targetの選択アルゴリズムを追加するなら、ここに書く
        targetObj = members[target];

        damages = new List<List<(int, DamageResist)>>();
        
        switch (abilityStatus.GetRange())
        {
            case AbilityStatus.Range.Single:
                damages.Add(new List<(int, DamageResist)>());    
                for(int i = 0; i < abilityStatus.GetAttackNum(); i++) { damages[0].Add(Damage(abilityStatus)); }
            break;

            case AbilityStatus.Range.Whole:
                targetObjects = Members.Instance.GetMembers();
                for(int i = 0; i < Members.Instance.GetMembers().Count; i++)
                {
                    damages.Add(new List<(int, DamageResist)>());
                    for(int j = 0; j < abilityStatus.GetAttackNum(); j++) { damages[i].Add(Damage(abilityStatus)); }
                }
            break;

            case AbilityStatus.Range.Auxil:
            break;
        }
        StartCoroutine(DamageView.Instance.ShowAbilityName(abilityStatus));
        casterInstance.StartAnimation(abilityStatus);
    }
    (int, DamageResist) Damage(AbilityStatus abilityStatus)
    {
        targetCharacter = targetObj.GetComponent<CharacterInstance>().GetMyCharacter();
        float c_attack = casterCharacter.GetParameter().attack, t_defense = targetCharacter.GetParameter().defense;
        const float min = 27f , max = 37f;

        float elementM11n = Merge_Element_and_AttackType_to_M11n(Get_Element_Resist(abilityStatus.GetElement(), targetCharacter), Get_AttackType_Resist(abilityStatus.GetAttackType(), targetCharacter));
        
        DamageResist ans2 = Translation_M11n_to_Resist(elementM11n);

        float random_A_Num = Random.Range(min,max) , random_D_Num = Random.Range(min*8,max*8);
        float baseN = (c_attack*c_attack*c_attack) / random_A_Num + random_A_Num;
        float damage = ((baseN * abilityStatus.GetMag()) * ((random_D_Num-t_defense)/random_D_Num)) * elementM11n;

        int ans1 = Mathf.FloorToInt(damage + 0.5f);

        return (ans1, ans2);
    }
}
