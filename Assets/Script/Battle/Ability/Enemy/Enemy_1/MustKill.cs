using UnityEngine;

public class MustKill :  Menu
{
    [SerializeField] AbilityStatus abilityStatus;
    public override async Awaitable Select(int target)
    {
        AbilityController.Instance.EscapeWhile();
        await AbilityView.Instance.ComfirmAbility(gameObject);

        DamageProcessor.Instance.DoEnemyAbility(abilityStatus, TurnController.Instance.currentId);
    }
}
