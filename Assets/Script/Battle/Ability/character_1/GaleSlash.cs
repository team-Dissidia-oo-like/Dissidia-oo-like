using UnityEngine;

public class GaleSlash : Menu
{
    [SerializeField] AbilityStatus abilityStatus;
    public override void Select(int target)
    {
        AbilityController.Instance.EscapeWhile();
        StartCoroutine(AbilityView.Instance.ComfirmAbility(GetComponent<RectTransform>()));

        DamageProcessor.Instance.DoAbility(abilityStatus, TurnController.Instance.currentId, target);
    }
}
