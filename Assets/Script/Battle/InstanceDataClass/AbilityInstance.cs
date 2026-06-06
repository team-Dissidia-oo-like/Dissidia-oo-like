using UnityEngine;

public class AbilityInstance : MonoBehaviour
{
    [SerializeField] AbilityStatus abilityStatus;
    public AbilityStatus GetAbilityStatus() => abilityStatus;
}
