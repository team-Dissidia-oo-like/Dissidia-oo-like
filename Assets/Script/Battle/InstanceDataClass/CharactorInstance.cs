using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class CharacterInstance : MonoBehaviour
{
    [SerializeField] Character myCharacter;
    public Character GetMyCharacter() => myCharacter;
    private Character.Parameter myParameter;
    public Character.Parameter GetMyParameter() => myParameter;
    private GameObject myHPObject;
    public GameObject GetMyHPObject() => myHPObject;
    public GameObject SetMyHPObject(GameObject obj) => myHPObject = obj;
    private int id;
    public int GetId() => id;
    int i = 0;
    List<List<(int, DamageResist)>> damages = new List<List<(int, DamageResist)>>();
    GameObject target;
    Animator animator;
    void Awake()
    {
        animator = GetComponent<Animator>();
        myParameter = new Character.Parameter(myCharacter.GetParameter());
    }
    public void SetId(int i) => id = i;
    void BeAttacked(int damage)
    {
        myParameter.hp -= damage;
        if(myCharacter.GetEnemy()) return;
        myHPObject.GetComponent<HPInstance>().UpdateHP(myParameter.hp);
    }
    public void StartAnimation(AbilityStatus abilityStatus)
    {
        string animationName = abilityStatus.GetName();
        animator.Play(animationName);
        i = 0;
        target = DamageProcessor.Instance.GetTarget();
        damages = DamageProcessor.Instance.GetDamages();
    }
    public void RenderDamage()
    {
        if(damages.Count == 1)
        { 
            StartCoroutine(DamageView.Instance.SingleDamage(target, damages[0][i]));
            target.GetComponent<CharacterInstance>().BeAttacked(damages[0][i].Item1);
        }
        else
        {
            var ans = new List<(int, DamageResist)>();
            foreach(var damage in damages){ans.Add(damage[i]);}

            StartCoroutine(DamageView.Instance.WholeDamage(DamageProcessor.Instance.GetTargets(), ans));
            for(int j = 0; j<DamageProcessor.Instance.GetTargets().Count; j++) DamageProcessor.Instance.GetTargets()[j].GetComponent<CharacterInstance>().BeAttacked(ans[j].Item1);
        }
        i++;
    }
    public void RenderTotalDamage()
    {
        if(damages.Count == 1)
        {
            List<int> ans = new List<int>();
            foreach(var damage in damages[0])
            {
                ans.Add(damage.Item1);
            }
            StartCoroutine(DamageView.Instance.SingleTotalDamage(target, ans.Sum()));
        }
        else
        {
            List<int> ans = new List<int>();
            foreach(var targetsDamage in damages)
            {
                List<int> ans2 = new List<int>();
                foreach(var damageResist in targetsDamage) ans2.Add(damageResist.Item1);
                ans.Add(ans2.Sum());
            }
            StartCoroutine(DamageView.Instance.WholeTotalDamage(DamageProcessor.Instance.GetTargets(), ans));
        }
    }
}
