using UnityEngine;

public class GaleSlash : Menu
{
    [SerializeField] AbilityStatus abilityStatus;
    public override async Awaitable Select(int target)
    {
        AbilityController.Instance.EscapeWhile();
        await AbilityView.Instance.ComfirmAbility(gameObject);

        DamageProcessor.Instance.DoAbility(abilityStatus, TurnController.Instance.currentId, target);
    }
}
