using System.Collections.Generic;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 味方情報パネルの1要素。キャラアイコンとHPバー(数値表示付き)を、CharacterStatus.CurrentHpの変動に合わせて更新する。
// パーティスロットアイコンは、CharacterStatus.Iconではなくパーティ内の並び順(PartyIndex)に応じて用意した3種のSpriteから出し分ける。
public class AllyStatus_ChildView : MonoBehaviour
{
    [SerializeField] Image _iconImage; // キャラクターアイコン
    [SerializeField] Slider _hpSlider; // 現在HPの割合を表示するスライダー(Interactable: OFF)
    [SerializeField] TMP_Text _hpText; // "現在HP/最大HP"の数値表示

    [SerializeField] Image _partySlotIconImage; // パーティスロット(1〜3番目)を表すアイコン
    [SerializeField] Sprite _player1Icon;
    [SerializeField] Sprite _player2Icon;
    [SerializeField] Sprite _player3Icon;
    [SerializeField] StatusEffectList_View _statusEffectList; // HPバー付近に置いた状態効果アイコン列

    static readonly Color AliveIconColor = Color.white;
    static readonly Color DeadIconColor = new Color32(100, 100, 100, 255);

    public void Setup(CharacterStatus character)
    {
        _iconImage.sprite = character.Icon;
        _partySlotIconImage.sprite = ResolvePartySlotIcon(character.PartyIndex);

        _hpSlider.minValue = 0;
        _hpSlider.maxValue = character.MaxHp;

        character.CurrentHp.Subscribe(hp => UpdateHp(hp, character.MaxHp)).AddTo(this);
    }

    // 状態効果のアイコン列を結びつける。HP等の初期化(Setup)とは独立して、ParentViewがSetupの直後に呼ぶ
    public void BindStatusEffects(Observable<IReadOnlyList<StatusEffectIconData>> effects)
    {
        if (_statusEffectList == null)
        {
            Debug.LogError($"{name} の{nameof(_statusEffectList)}が設定されていません。Inspectorで設定してください。");
            return;
        }
        _statusEffectList.Bind(effects);
    }

    void UpdateHp(int currentHp, int maxHp)
    {
        _hpSlider.value = currentHp;
        _hpText.text = $"{currentHp}/{maxHp}";
        _iconImage.color = currentHp <= 0 ? DeadIconColor : AliveIconColor;
    }

    Sprite ResolvePartySlotIcon(int partyIndex) => partyIndex switch
    {
        0 => _player1Icon,
        1 => _player2Icon,
        _ => _player3Icon,
    };
}
