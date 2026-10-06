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
    public List<AttributeTypeResistanceEntry> AttributeResistance = new();
    public List<AttackTypeResistanceEntry> AttackTypeResistance = new();

    public Sprite Icon;

    // このキャラが戦闘開始時から持つ特殊パラメータ(例: ボルテージャーならボルテージ)。空なら何も持たない
    public List<SpecialParameterDataAsset> SpecialParameters = new();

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

[Serializable]
public struct AttributeTypeResistanceEntry
{
    public AttributeType Type;
    public float Value;
}

[Serializable]
public struct AttackTypeResistanceEntry
{
    public AttackType Type;
    public float Value;
}
