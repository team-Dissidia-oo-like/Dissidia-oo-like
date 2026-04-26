using UnityEngine;

public class Arrow : Ability
{
    private enum Angle
    {
        Up,
        Down
    }

    [SerializeField] Angle angle;

    public override void select()
    {
        throw new System.NotImplementedException();
    }
}
