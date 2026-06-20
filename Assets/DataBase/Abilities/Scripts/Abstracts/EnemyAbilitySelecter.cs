using System.Collections.Generic;
using TMPro;
using UnityEngine;
using System.Collections;

public abstract class EnemyAbilitySelecter : MonoBehaviour
{
    protected List<GameObject> members = new List<GameObject>();
    protected List<Charactor> charactors = new List<Charactor>();
    protected List<AbilityStatus> myAbilityStatuses = new List<AbilityStatus>();
    [SerializeField] GameObject abilityNamePanel;
    protected async Awaitable GetContext()
    {
        members = Members.Instance.GetMembers();
        foreach(var memberOnj in members)
        {
            var charactor = memberOnj.GetComponent<CharactorInstance>().GetMyCharactor();
            charactors.Add(charactor);
        }
        foreach (var abilityObj in gameObject.GetComponent<CharactorInstance>().GetMyCharactor().GetAbilities())
        {
            myAbilityStatuses.Add(abilityObj.GetComponent<AbilityInstance>().GetAbilityStatus());
        }
    }
    protected AbilityStatus RandomChoice_Ability(List<AbilityStatus> abilityStatuses)//継承先のクラスでランダム抽出の範囲を指定する
    {
        return abilityStatuses[Random.Range(0, abilityStatuses.Count)];
    }
    public abstract Awaitable Select(int myId);
}
