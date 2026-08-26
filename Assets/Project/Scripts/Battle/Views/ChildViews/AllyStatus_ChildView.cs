using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 味方情報パネルの1要素。キャラアイコンとHPバー(数値表示付き)を、CharacterStatus.CurrentHpの変動に合わせて更新する。
public class AllyStatus_ChildView : MonoBehaviour
{
    [SerializeField] Image _iconImage; // キャラクターアイコン
    [SerializeField] Image _hpFillImage; // HPバーの塗りつぶし(Type: Filled / Fill Method: Horizontal)
    [SerializeField] TMP_Text _hpText; // "現在HP/最大HP"の数値表示

    public void Setup(CharacterStatus character)
    {
        _iconImage.sprite = character.Icon;

        character.CurrentHp.Subscribe(hp => UpdateHp(hp, character.MaxHp)).AddTo(this);
    }

    void UpdateHp(int currentHp, int maxHp)
    {
        _hpFillImage.fillAmount = maxHp > 0 ? (float)currentHp / maxHp : 0f;
        _hpText.text = $"{currentHp}/{maxHp}";
    }
}
