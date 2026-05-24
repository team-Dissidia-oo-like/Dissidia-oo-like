using UnityEngine;

public class Arrow : Menu
{
    [SerializeField] bool isUp = false;
    public override async Awaitable Select(int target = 0)
    {
        await AbilityController.Instance.ChangeActiveMenu(isUp);
    }
}
