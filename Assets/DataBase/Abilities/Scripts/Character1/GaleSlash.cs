using UnityEngine;

public class GaleSlash : Menu
{
    public override void Select(int target)
    {
        AbilityController.Instance.EscapeWhile();
    }
}
