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

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
