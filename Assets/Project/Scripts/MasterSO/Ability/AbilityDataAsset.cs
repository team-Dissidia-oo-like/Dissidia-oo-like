using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "AbilityData", menuName = "Scriptable Objects/AbilityDataAsset")]
public class AbilityDataAsset : ScriptableObject
{
    [SerializeField, ReadOnly] string id;
    public string Id => id;
    public string Name;

    public float Power;
    public int AttackCount;
    public AttackType AttackType;
    public AttributeType Attribute;
    public AbilityTarget Target;

    public BuffDataAsset[] TriggeredBuffs;
    public DebuffDataAsset[] TriggeredDebuffs;

    // 発動時に再生するAnimatorのstate名(Animator.Playで直接指定する)。キャラクターごとに同名のstateを用意する運用とする
    public string MotionStateName;

    public virtual int CalculateAttackCount(IAbilityContext context) => AttackCount;

    // 発動時に再生するAnimatorのstate名を使用者の状態から決める。既定は固定のMotionStateName。
    // 攻撃回数を変える派生は、その攻撃回数ぶんのOnHitを置いたstateを返すこと(OnHitの数とヒット数を一致させるため)
    public virtual string ResolveMotionStateName(IAbilityContext context) => MotionStateName;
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
