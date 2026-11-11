using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// アビリティ選択リストの1項目。選択中/非選択で背景フレーム(ability_on_icon/ability_off_icon)を切り替える。
// 使えないアビリティ(IsUsable=false)は枠と名前と残り回数を_unusableColorで乗算してグレーにする(D-146)。
// 内容が変化しているアビリティを裏返した後の変化用パネル(AbilitySelectEnhancedObject)も、このクラスで変化後の表示名を出す。
// EX(チャージのあるアビリティ)は、残り回数と同じ位置に「EX」入りの円形ゲージを出し、溜まった割合だけ上から時計回りに塗る。満タンなら光らせる
public class AbilitySelect_ChildView : MonoBehaviour
{
    [SerializeField] Image _frameImage;
    [SerializeField] Sprite _onImage;
    [SerializeField] Sprite _offImage;
    [SerializeField] TMP_Text _nameText;
    [SerializeField] TMP_Text _usesText; // 残り使用回数を数字だけ(例: 3)で出すテキスト。無制限のアビリティでは隠す
    [SerializeField] Color _skipUseCostColor = new(0.3f, 0.9f, 0.3f, 1f); // 使っても回数が減らないとき(大地の魔力など)の残り回数の色
    [SerializeField] GameObject _exGaugeRoot; // EXの円形ゲージ一式の親(下地・塗り・「EX」の文字・光)。チャージの要らないアビリティでは隠す
    [SerializeField] Image _exGaugeFill; // ゲージの塗り。Image TypeをFilled・Radial360・上から時計回りにしておき、fillAmountにチャージの割合を入れる
    [SerializeField] GameObject _exGaugeFullGlow; // 満タンのときだけ出す光(_exGaugeRootの子)
    [SerializeField] Color _unusableColor = new(0.5f, 0.5f, 0.5f, 1f); // 使えないアビリティの枠・名前に乗算する色(グレーアウト用)
    [SerializeField] Image _attackTypeIcon; // 攻撃タイプのアイコンを出すImage。未設定ならアイコンを切り替えない
    [SerializeField] Sprite _meleeIcon;  // 近接物理(AttackType.Melee)のアイコン
    [SerializeField] Sprite _rangedIcon; // 遠距離物理(AttackType.Ranged)のアイコン
    [SerializeField] Sprite _magicIcon;  // 魔法(AttackType.Magic)のアイコン

    public RectTransform RectTransform => (RectTransform)transform;

    // 非表示演出で「選択されたアビリティ」を特定するために公開する
    public AbilityDataAsset Ability { get; private set; }

    // 変化後の表示名(EnhancedName)で表示しているか。裏返した後の変化用パネルならtrue
    public bool IsShowingEnhancedName { get; private set; }

    // 詳細説明の吹き出しに出すアビリティ。裏返した後はすり替わり先(例: 憑依斬(濡鳥))、それ以外はAbility
    public AbilityDataAsset DetailAbility { get; private set; }

    Color _frameDefaultColor;
    Color _nameDefaultColor;
    Color _usesDefaultColor;
    // 使えないときにグレーにする、ゲージの光以外のGraphic(下地・塗り・文字)と元の色
    (Graphic graphic, Color defaultColor)[] _exGaugeGraphics = System.Array.Empty<(Graphic, Color)>();

    void Awake()
    {
        // プレハブに設定された元の色を覚えておき、使える/使えないで乗算の元に使う
        _frameDefaultColor = _frameImage.color;
        _nameDefaultColor = _nameText.color;
        _usesDefaultColor = _usesText.color;
        // ゲージは子のGraphicをまとめて集める(部品ごとにフィールドを持たない)。光は満タン=使えるときしか出ないので除く。
        // ゲージを置いていないパネル(未設定)ではゲージを扱わない
        if (_exGaugeRoot != null)
        {
            _exGaugeGraphics = _exGaugeRoot.GetComponentsInChildren<Graphic>(true)
                .Where(g => _exGaugeFullGlow == null || !g.transform.IsChildOf(_exGaugeFullGlow.transform))
                .Select(g => (g, g.color))
                .ToArray();
        }
    }

    // showEnhancedNameがtrueなら、アビリティ名の代わりに変化後の表示名を出す(裏返した後の変化用パネル向け)
    public void Setup(AbilitySelectElement element, bool showEnhancedName = false)
    {
        Ability = element.Ability;
        IsShowingEnhancedName = showEnhancedName;
        DetailAbility = showEnhancedName ? element.ResolvedAbility : element.Ability;
        _nameText.text = showEnhancedName ? element.EnhancedName : element.Ability.Name;
        // 攻撃タイプのアイコンは、名前・詳細説明と同じアビリティ(裏返した後ならすり替わり先)のものを出す
        if (_attackTypeIcon != null) _attackTypeIcon.sprite = ResolveAttackTypeIcon(DetailAbility.AttackType);

        var tint = element.IsUsable ? Color.white : _unusableColor;
        _frameImage.color = _frameDefaultColor * tint;
        _nameText.color = _nameDefaultColor * tint;

        // 回数に限りのあるアビリティだけ残り回数を出す。使い切って0になってもグレーで出し続ける。
        // 使っても回数が減らないときは緑で出す
        _usesText.gameObject.SetActive(element.RemainingUses.HasValue);
        _usesText.text = element.RemainingUses.HasValue ? element.RemainingUses.Value.ToString() : "";
        _usesText.color = (element.SkipsUseCost ? _skipUseCostColor : _usesDefaultColor) * tint;

        // チャージのあるアビリティ(EX)だけゲージを出す。溜まっていなければ使えないので、残り回数と同じくグレーで出す
        if (_exGaugeRoot != null)
        {
            _exGaugeRoot.SetActive(element.ChargeRatio.HasValue);
            var chargeRatio = element.ChargeRatio ?? 0f;
            if (_exGaugeFill != null) _exGaugeFill.fillAmount = chargeRatio;
            if (_exGaugeFullGlow != null) _exGaugeFullGlow.SetActive(chargeRatio >= 1f);
            foreach (var (graphic, defaultColor) in _exGaugeGraphics)
            {
                graphic.color = defaultColor * tint;
            }
        }
    }

    public void SetSelected(bool isSelected)
    {
        _frameImage.sprite = isSelected ? _onImage : _offImage;
    }

    Sprite ResolveAttackTypeIcon(AttackType attackType) => attackType switch
    {
        AttackType.Ranged => _rangedIcon,
        AttackType.Magic => _magicIcon,
        _ => _meleeIcon,
    };
}
