using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 敵情報パネルの1要素。名前・アルファベットID・HPバー(パーセント表示)をCharacterStatus.CurrentHpの変動に合わせて更新する。
// 敵の詳細HPはユーザーに開示しない仕様のため、_hpTextは常に割合(%)のみを表示し実数値は出さない。
public class EnemyStatus_ChildView : MonoBehaviour
{
    [SerializeField] TMP_Text _nameText; // 敵の名前(CharacterStatus.Name、不変のため初期化時に1回だけ設定)
    [SerializeField] Image _idImage; // アルファベットID画像(A/B/C)。PartyIndexから算出したSpriteを初期化時に1回だけ設定
    [SerializeField] Sprite _idAIcon;
    [SerializeField] Sprite _idBIcon;
    [SerializeField] Sprite _idCIcon;
    [SerializeField] Slider _hpSlider; // HP割合を表示するスライダー(Interactable: OFF)
    [SerializeField] TMP_Text _hpText; // HP割合の数値表示(例: "80%")

    RectTransform _rectTransform;
    RectTransform _canvasRectTransform; // 自身が属するCanvasのRectTransform(ScreenPointToLocalPointInRectangle用)
    Transform _target; // 頭上表示の追従先(敵の3Dオブジェクトのtransform)。未設定の間は追従しない
    Camera _worldCamera; // _targetのワールド座標をスクリーン座標に変換するためのカメラ
    Vector3 _headOffset; // _targetのワールド座標からのオフセット(頭上に少し浮かせる)

    void Awake()
    {
        _rectTransform = (RectTransform)transform;
    }

    public void Setup(CharacterStatus character)
    {
        _nameText.text = character.Name;
        _idImage.sprite = ResolveIdIcon(character.PartyIndex);

        _hpSlider.minValue = 0;
        _hpSlider.maxValue = character.MaxHp;

        character.CurrentHp.Subscribe(hp => UpdateHp(hp, character.MaxHp)).AddTo(this);
    }

    // 頭上表示の追従先を設定する。敵の3Dオブジェクト配置(FieldCharacter_ParentView)の完了後に呼ばれる
    public void SetTrackingTarget(Transform target, RectTransform canvasRectTransform, Camera worldCamera, Vector3 headOffset)
    {
        _target = target;
        _canvasRectTransform = canvasRectTransform;
        _worldCamera = worldCamera;
        _headOffset = headOffset;
    }

    void LateUpdate()
    {
        if (_target == null) return;

        var screenPoint = _worldCamera.WorldToScreenPoint(_target.position + _headOffset);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRectTransform, screenPoint, null, out var localPoint);
        _rectTransform.anchoredPosition = localPoint;
    }

    void UpdateHp(int currentHp, int maxHp)
    {
        _hpSlider.value = currentHp;
        _hpText.text = $"{Mathf.RoundToInt(currentHp / (float)maxHp * 100f)}%";
    }

    // PartyIndex(0始まり)をアルファベットID画像(Enemy_A/B/C.png)に変換する
    Sprite ResolveIdIcon(int partyIndex) => partyIndex switch
    {
        0 => _idAIcon,
        1 => _idBIcon,
        _ => _idCIcon,
    };
}
