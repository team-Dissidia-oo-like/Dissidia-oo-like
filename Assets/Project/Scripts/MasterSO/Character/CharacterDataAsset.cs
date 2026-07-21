using System;
using System.Collections.Generic;
using NUnit.Framework.Constraints;
using UnityEngine;

public class CharacterDataAsset : ScriptableObject
{
    public int ID;
    public string Name; 
    public int HP;
    public float Attack;
    public float Defense;
    public float Speed;
    public Dictionary<AttributeType, float> AttributeResistance = new Dictionary<AttributeType, float>();
    public Dictionary<AttackType, float> AttackTypeResistance = new Dictionary<AttackType, float>();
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
