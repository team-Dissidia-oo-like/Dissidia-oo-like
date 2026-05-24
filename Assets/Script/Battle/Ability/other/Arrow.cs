using UnityEngine;

public class Arrow : Menu
{
    [SerializeField] bool isUp = false;
    public override void Select(int target = 0)
    {
        AbilityController.Instance.ChangeActiveMenu(isUp);
    }
}
