using Unity.Collections;
using UnityEngine;

[CreateAssetMenu(fileName = "AbilityData", menuName = "Scriptable Objects/AbilityDataAsset")]
public class AbilityDataAsset : ScriptableObject
{
    [ReadOnly] string id;
    public string Id => id;
    public string Name;

    public float Power;
    public int AttackCount;
    public AttackType AttackType;
    public AttributeType Attribute;
    public AbilityTarget Target;

    public BuffDataAsset[] TriggeredBuffs;
    public DebuffDataAsset[] TriggeredDebuffs;

    public virtual int CalculateAttackCount(IAbilityContext context) => AttackCount;
    public virtual float CalculatePower(IAbilityContext context) => Power;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
