using UnityEngine;

public class AquaSlicer : Menu
{
    [SerializeField] AbilityStatus abilityStatus;
    public override async Awaitable Select(int target)
    {
        AbilityController.Instance.EscapeWhile();
        await AbilityView.Instance.ComfirmAbility(gameObject);

        DamageProcessor.Instance.DoMemberAbility(abilityStatus, TurnController.Instance.currentId, target);
    }
}
