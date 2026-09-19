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
    [SerializeField] RectTransform _stopperLine; // HPストッパー(現在アクティブな段)の位置を示す区切り線(StoperLine)。_hpSlider直下に配置し、x方向のアンカーをStopHp/MaxHpの割合に合わせて動かす。未接続(null)なら何もしない

    CharacterStatus _character;
    RectTransform _rectTransform;
    RectTransform _canvasRectTransform; // 自身が属するCanvasのRectTransform(ScreenPointToLocalPointInRectangle用)
    Transform _target; // 頭上表示の追従先(敵の3Dオブジェクトのtransform)。未設定の間は追従しない
    Camera _worldCamera; // _targetのワールド座標をスクリーン座標に変換するためのカメラ
    Vector3 _headOffset; // _targetのワールド座標からのオフセット(頭上に少し浮かせる)
    int _lastCameraPixelWidth = -1; // 直近の座標計算時点のカメラ解像度(画面サイズ変化の検知用)
    int _lastCameraPixelHeight = -1;

    void Awake()
    {
        _rectTransform = (RectTransform)transform;
    }

    public void Setup(CharacterStatus character)
    {
        _character = character;
        _nameText.text = character.Name;
        _idImage.sprite = ResolveIdIcon(character.PartyIndex);

        _hpSlider.minValue = 0;
        _hpSlider.maxValue = character.MaxHp;

        character.CurrentHp.Subscribe(hp => UpdateHp(hp, character.MaxHp)).AddTo(this);

        RefreshStopperLine();
    }

    // HPストッパー(CharacterStatus.HpStopper、現在アクティブな段)の位置に_stopperLineを合わせる。
    // ストッパーが無い(未設定・全段解除済み)場合は非表示にする。
    // CurrentHpの変動だけでは検知できない(解除確定の瞬間にHPが変化するとは限らないため)ため、
    // EnemyStatus_ParentViewがHpStopperReleaseNoticeState.OnNoticeRequested(=いずれかの敵の
    // ストッパーが解除されたタイミング)のたびに全敵ぶん呼び出す
    public void RefreshStopperLine()
    {
        if (_stopperLine == null) return;

        var stopper = _character.HpStopper;
        _stopperLine.gameObject.SetActive(stopper != null);
        if (stopper == null) return;

        var normalizedX = Mathf.Clamp01((float)stopper.StopHp / _character.MaxHp);
        _stopperLine.anchorMin = new Vector2(normalizedX, _stopperLine.anchorMin.y);
        _stopperLine.anchorMax = new Vector2(normalizedX, _stopperLine.anchorMax.y);
    }

    // 頭上表示の追従先を設定する。敵の3Dオブジェクト配置(FieldCharacter_ParentView)の完了後に呼ばれる
    public void SetTrackingTarget(Transform target, RectTransform canvasRectTransform, Camera worldCamera, Vector3 headOffset)
    {
        _target = target;
        _canvasRectTransform = canvasRectTransform;
        _worldCamera = worldCamera;
        _headOffset = headOffset;

        UpdateTrackingPosition();
    }

    // 敵オブジェクト・カメラのワールド座標は戦闘中に変化しないため、
    // 座標変換(WorldToCanvasUtility.Convert)自体は画面解像度(カメラのピクセルサイズ)が
    // 前回計算時から変化した場合のみ行う(ウィンドウリサイズ・解像度変更・画面回転などへの追従のため)。
    // 変化が無いフレームは軽量な整数比較のみで済ませる
    void LateUpdate()
    {
        if (_target == null) return;
        if (_worldCamera.pixelWidth == _lastCameraPixelWidth && _worldCamera.pixelHeight == _lastCameraPixelHeight) return;

        UpdateTrackingPosition();
    }

    void UpdateTrackingPosition()
    {
        _rectTransform.anchoredPosition = WorldToCanvasUtility.Convert(_target.position + _headOffset, _worldCamera, _canvasRectTransform);
        _lastCameraPixelWidth = _worldCamera.pixelWidth;
        _lastCameraPixelHeight = _worldCamera.pixelHeight;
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
