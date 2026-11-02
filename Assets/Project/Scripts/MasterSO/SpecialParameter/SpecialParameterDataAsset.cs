using UnityEngine;

[CreateAssetMenu(fileName = "SpecialParameterData", menuName = "Scriptable Objects/SpecialParameterDataAsset")]
public class SpecialParameterDataAsset : ScriptableObject
{
    [SerializeField, ReadOnly] string id;
    public string Id => id;
    public string Name;

    public int InitialValue;
    public int MaxValue;

    // 持ち主自身の行動が終わるたびに増える量。0なら行動終了では増えない(ボルテージは1)
    public int IncrementOnOwnTurnEnd;

    // バフ・デバフ確認画面(Dキー)で、この特殊パラメータの行を開いたときに出す説明文
    [TextArea] public string Description;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
