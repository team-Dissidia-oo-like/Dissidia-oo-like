using System.Collections.Generic;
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

    // ダメージ計算に収まらない追加効果(バフ奪取・デバフ付与・行動順操作など)を発動する。デフォルトは何もしない。
    public virtual void ApplyAdditionalEffect(
        string userId,
        string targetId,
        StatusEffectManager statusEffectManager,
        TurnOrderCalculator turnOrderCalculator,
        IReadOnlyList<CharacterStatus> characters)
    {
    }

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
