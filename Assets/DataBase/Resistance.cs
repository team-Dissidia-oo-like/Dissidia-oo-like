using UnityEngine;
using System.Collections.Generic;

public enum DamageResist
{
    Normal,
    Weak,
    Resist,
    Invincible,
    Immune
}

[System.Serializable]
public struct ElementResist
{
    public Element element; // ここに作成したFireやWaterをアサインする
    public DamageResist resist; // 耐性値（質的）
}
[System.Serializable]
public struct TypeResist
{
    public AttackType attackType;
    public DamageResist resist;
}