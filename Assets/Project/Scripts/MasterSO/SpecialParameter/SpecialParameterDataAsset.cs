using Unity.Collections;
using UnityEngine;

[CreateAssetMenu(fileName = "SpecialParameterData", menuName = "Scriptable Objects/SpecialParameterDataAsset")]
public class SpecialParameterDataAsset : ScriptableObject
{
    [ReadOnly] string id;
    public string Id => id;
    public string Name;

    public int InitialValue;
    public int MaxValue;

    // 持ち主自身の行動が終わるたびに増える量。0なら行動終了では増えない(ボルテージは1)
    public int IncrementOnOwnTurnEnd;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
