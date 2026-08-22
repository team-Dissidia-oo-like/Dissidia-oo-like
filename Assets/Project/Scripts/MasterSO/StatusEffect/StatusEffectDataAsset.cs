using Unity.Collections;
using UnityEngine;

public abstract class StatusEffectDataAsset : ScriptableObject
{
    [ReadOnly] string id;
    public string Id => id;
    public string Name;

    public int DurationTurns;
    public EffectFrame Frame;

    // 効果が付与/解除された瞬間に発生するゲームプレイ上の副作用(ステータス増減、相互排他の解除など)。
    // デフォルトは何もしない。targetはStatusEffectManagerがcharacterIdから解決できなかった場合nullになりうる。
    public virtual void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
    }

    public virtual void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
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
