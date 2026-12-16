using TMPro;
using UnityEngine;

// アビリティ名表示ポップアップ(AbilityNameObject)。FieldCharacter_ParentViewが
// モーション再生開始と同時にInstantiateし、Setupでアビリティ名を設定してから一定時間後に破棄する。
public class AbilityNameObject_View : MonoBehaviour
{
    [SerializeField] TMP_Text _nameText;

    public void Setup(string abilityName)
    {
        _nameText.text = abilityName;
    }
}
