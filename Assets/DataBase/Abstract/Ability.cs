using System;
using System.Collections.Generic;
using UnityEngine;

public abstract class Ability : MonoBehaviour
{
    [SerializeField]protected AbilityStatus ability;
    protected string abilityName;
    protected int ammo;
    protected AbilityStatus.Range range;
    protected List<AttackType> attackType = new List<AttackType>();
    protected List<Element> element = new List<Element>();
    protected List<Charactor> enemies;
    protected int target;

    void Awake()
    {
        abilityName = ability.GetName();
        ammo = ability.GetAmmo();
        range = ability.GetRange();
        attackType = ability.GetAttackType();
        element = ability.GetElement();

        enemies = TurnMnager.Instance.GetEnemies();
    }
    public abstract void select();
}
