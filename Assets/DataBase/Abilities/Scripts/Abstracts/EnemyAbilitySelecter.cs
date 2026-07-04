using System.Collections.Generic;
using UnityEngine;

public abstract class EnemyAbilitySelecter : MonoBehaviour
{
    protected List<GameObject> members = new List<GameObject>();
    protected List<Character> characters = new List<Character>();
    protected List<AbilityStatus> myAbilityStatuses = new List<AbilityStatus>();
    [SerializeField] GameObject abilityNamePanel;
    protected async Awaitable GetContext()
    {
        members = Members.Instance.GetMembers();
        foreach(var memberOnj in members)
        {
            var character = memberOnj.GetComponent<CharacterInstance>().GetMyCharacter();
            characters.Add(character);
        }
        foreach (var abilityObj in gameObject.GetComponent<CharacterInstance>().GetMyCharacter().GetAbilities())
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
