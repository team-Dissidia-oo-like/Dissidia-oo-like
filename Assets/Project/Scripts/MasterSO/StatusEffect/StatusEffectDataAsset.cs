using Unity.Collections;
using UnityEngine;

public abstract class StatusEffectDataAsset : ScriptableObject
{
    [ReadOnly] string id;
    public string Id => id;
    public string Name;

    public int DurationTurns;
    public EffectFrame Frame;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
