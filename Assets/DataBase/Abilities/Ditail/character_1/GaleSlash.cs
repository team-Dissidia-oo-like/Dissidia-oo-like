using UnityEngine;

public class GaleSlash : Ability
{
    public override void select()
    {
        target = (int)Controller.Instance.GetTarget();
        Charactor targetEnemy = enemies[target];

        
    }
}
