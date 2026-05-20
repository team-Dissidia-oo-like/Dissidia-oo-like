using UnityEngine;

public class GaleSlash : Menu
{
    public override async Awaitable Select(int target)
    {
        AbilityController.Instance.EscapeWhile();
    }
}
