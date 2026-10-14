using System.Collections.Generic;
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
    [SerializeField] GameObject _stopperLinePrefab; // HPストッパーの各段の位置を示す区切り線(StoperLine)のプレハブ。段の数だけ_stopperLineParent直下にInstantiateする。未設定(null)なら何もしない
    [SerializeField] RectTransform _stopperLineParent; // _stopperLinePrefabの生成先。_hpSliderのBackground(Fillと同じ階層)を割り当てる
    [SerializeField] StatusEffectList_View _statusEffectList; // HPバー付近に置いた状態効果アイコン列

    CharacterStatus _character;
    readonly List<(HpStopper stopper, GameObject marker)> _stopperLines = new(); // 生成済みの区切り線と、対応する段(HpStopper)の組。段がIsReleasedになったら対応する区切り線だけ破棄する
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

        CreateStopperLines();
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

    // 設定されている段(現在アクティブなHpStopper + HpStopperQueueの残り全段)ぶん、StopHp/MaxHpの
    // 割合の位置に_stopperLinePrefabをInstantiateする。この時点(戦闘開始前のSetup呼び出し時)では
    // まだどの段も解除されていないため、ここで全段ぶん一度だけ生成すれば以降は生成し直す必要が無い
    void CreateStopperLines()
    {
        if (_stopperLinePrefab == null) return;

        var stages = new List<HpStopper>();
        if (_character.HpStopper != null) stages.Add(_character.HpStopper);
        stages.AddRange(_character.HpStopperQueue);

        foreach (var stopper in stages)
        {
            var normalizedX = Mathf.Clamp01((float)stopper.StopHp / _character.MaxHp);
            var marker = Instantiate(_stopperLinePrefab, _stopperLineParent);
            var markerRect = (RectTransform)marker.transform;
            markerRect.anchorMin = new Vector2(normalizedX, markerRect.anchorMin.y);
            markerRect.anchorMax = new Vector2(normalizedX, markerRect.anchorMax.y);
            _stopperLines.Add((stopper, marker));
        }
    }

    // 解除が確定した段(HpStopper.IsReleased)に対応する区切り線だけを破棄する。各区切り線は固有のStopHp値の
    // 位置に固定なので、解除後に位置を動かす必要は無く「対応する段が解除されたら消す」だけでよい。
    // CurrentHpの変動だけでは解除確定のタイミングを検知できない(HPが変化しないまま確定することがあるため)
    // ため、EnemyStatus_ParentViewがHpStopperReleaseNoticeState.OnNoticeRequested(=いずれかの敵の
    // ストッパー解除が確定したタイミング)のたびに全敵ぶん呼び出す
    public void RefreshStopperLine()
    {
        for (var i = _stopperLines.Count - 1; i >= 0; i--)
        {
            var (stopper, marker) = _stopperLines[i];
            if (!stopper.IsReleased) continue;

            if (marker != null) Destroy(marker);
            _stopperLines.RemoveAt(i);
        }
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
