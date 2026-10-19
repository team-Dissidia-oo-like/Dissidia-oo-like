using TMPro;
using UnityEngine;

// アビリティの詳細説明を表示する吹き出しウィンドウ。シーンにあらかじめ1つだけ配置しておき、
// BattleMenu_ParentViewがSetActiveで表示/非表示を切り替え、選択中のアビリティパネルの位置へ動かす(Instantiate/Destroyはしない)。
// 吹き出しのしっぽ(パネルを指す三角)は画像として持たせ、RectTransformのpivotをしっぽの先端に置く前提とする。
public class AbilityDetail_ChildView : MonoBehaviour
{
    [SerializeField] TMP_Text _nameText; // アビリティ名を表示するテキスト
    [SerializeField] TMP_Text _descriptionText; // 説明文(AbilityDataAsset.Description)を表示するテキスト

    public RectTransform RectTransform => (RectTransform)transform;

    public void Setup(AbilityDataAsset ability)
    {
        _nameText.text = ability.Name;
        _descriptionText.text = ability.Description;
    }
}
