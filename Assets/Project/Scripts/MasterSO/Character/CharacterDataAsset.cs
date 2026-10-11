using System;
using System.Collections.Generic;
using UnityEngine;

public class CharacterDataAsset : ScriptableObject
{
    [SerializeField, ReadOnly] string id;
    public string Id => id;
    public string Name; 
    public int HP;
    public float Attack;
    public float Defense;
    public float Speed;
    public List<AttributeTypeResistanceEntry> AttributeResistance = new();
    public List<AttackTypeResistanceEntry> AttackTypeResistance = new();

    public Sprite Icon;

    // 戦闘フィールドに生成する3Dモデルのプレハブ。未設定(null)ならFieldCharacter_ParentView側の既定プレハブで生成する
    public GameObject ModelPrefab;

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
