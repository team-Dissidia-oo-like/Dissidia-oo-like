using System.Collections.Generic;
using UnityEngine;

public class GaleSlash : Ability
{
    public override void select()
    {
        SetUp();

        Delegates.Instance.BeforeAct?.Invoke();

        
    }
}
