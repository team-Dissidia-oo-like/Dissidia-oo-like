using System;
using System.Collections.Generic;
using NUnit.Framework.Constraints;
using Unity.Collections;
using UnityEngine;

public class CharacterDataAsset : ScriptableObject
{
    [ReadOnly] string id;
    public string Id => id;
    public string Name; 
    public int HP;
    public float Attack;
    public float Defense;
    public float Speed;
    public Dictionary<AttributeType, float> AttributeResistance = new Dictionary<AttributeType, float>();
    public Dictionary<AttackType, float> AttackTypeResistance = new Dictionary<AttackType, float>();

    public Sprite Icon;
    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
public enum AttributeType
{
    None,
    Fire,
    Water,
    Thunder,
    Wind,
    Earth,
    Light,
    Dark
}
public enum AttackType
{
    Melee,
    Ranged,
    Magic
}
