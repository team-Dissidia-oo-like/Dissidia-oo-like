using System.Collections.Generic;
using UnityEngine;

public class CharactorInstance : MonoBehaviour
{
    [SerializeField] Charactor myCharactor;
    public Charactor GetCharactor() => myCharactor;
    private Charactor.Parameter myParameter;
    private int id;
    public int GetId() => id;
    int i = 0;
    List<(int, DamageResist)> damages = new List<(int, DamageResist)>();
    GameObject target;
    Animator animator;
    void Start()
    {
        animator = GetComponent<Animator>();
        myParameter = new Charactor.Parameter(myCharactor.GetParameter());
    }
    public void SetId(int i) => id = i;
    void BeAttacked(int damage)
    {
        myParameter.hp -= damage;
        Debug.Log($"{myCharactor.name}HP : {myParameter.hp}");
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
        
        StartCoroutine(DamageView.Instance.SingleDamage(target, damages[i]));
        target.GetComponent<CharactorInstance>().BeAttacked(damages[i].Item1);
        i++;
    }
    public void RenderTotalDamage()
    {
        List<int> _ = new List<int>();
        foreach(var damage in damages)
        {
            _.Add(damage.Item1);
        }
        StartCoroutine(DamageView.Instance.TotalDamage(target, _));
    }
}
