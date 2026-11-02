using System.Collections.Generic;
using R3;
using TMPro;
using UnityEngine;

// キャラクター1体ぶんの状態効果アイコン列を、そのキャラクターの3Dモデルの頭上に追従表示する。
// アイコン列の中身(10個の使い回し・件数ぶんの表示)はStatusEffectList_Viewが担い、ここは位置合わせだけを行う。
// 追従の作りはEnemyStatus_ChildViewの頭上追従と同じで、座標変換は画面解像度が変わったときだけやり直す。
public class StatusEffectOverhead_ChildView : MonoBehaviour
{
    [SerializeField] StatusEffectList_View _statusEffectList; // 頭上に並べる状態効果アイコン列
    [SerializeField] TMP_Text _specialParameterText; // 頭上に出す特殊パラメータ(ボルテージ)の値。持たないキャラでは非表示にする

    Transform _target; // 追従先(キャラクターの3Dモデルのtransform)。未設定の間は追従しない
    RectTransform _canvasRectTransform; // 自身が属するCanvas(のRoot)のRectTransform。ScreenPointToLocalPointInRectangle用
    Camera _worldCamera; // _targetのワールド座標をスクリーン座標に変換するためのカメラ
    Vector3 _worldOffset; // _targetのワールド座標からのオフセット(頭上に浮かせる)
    Vector2 _canvasOffset; // 変換後のCanvas座標に足すずらし量(敵は頭上の敵パネルと重ならないよう上へずらす)
    int _lastCameraPixelWidth = -1; // 直近の座標計算時点のカメラ解像度(画面サイズ変化の検知用)
    int _lastCameraPixelHeight = -1;

    public void Bind(Observable<IReadOnlyList<StatusEffectIconData>> effects)
    {
        if (_statusEffectList == null)
        {
            Debug.LogError($"{name} の{nameof(_statusEffectList)}が設定されていません。Inspectorで設定してください。");
            return;
        }
        _statusEffectList.Bind(effects);
    }

    // 特殊パラメータの表示を流れに合わせて書き換える。textがnull(特殊パラメータを持たないキャラ)なら表示を消す
    public void BindSpecialParameter(Observable<string> text)
    {
        if (_specialParameterText == null) return;
        if (text == null)
        {
            _specialParameterText.gameObject.SetActive(false);
            return;
        }
        _specialParameterText.gameObject.SetActive(true);
        text.Subscribe(value => _specialParameterText.text = value).AddTo(this);
    }

    // 追従先を設定し、その場で1回位置を合わせる。キャラクターの3Dモデル配置(戦闘開始演出)の完了後に呼ばれる
    public void SetTrackingTarget(Transform target, RectTransform canvasRectTransform, Camera worldCamera, Vector3 worldOffset, Vector2 canvasOffset)
    {
        _target = target;
        _canvasRectTransform = canvasRectTransform;
        _worldCamera = worldCamera;
        _worldOffset = worldOffset;
        _canvasOffset = canvasOffset;

        UpdateTrackingPosition();
    }

    // キャラクター・カメラのワールド座標は戦闘中に変化しない前提のため、解像度が前回計算時から変わったときだけ変換し直す
    void LateUpdate()
    {
        if (_target == null || _worldCamera == null) return;
        // 追従先(倒されて非表示になった敵)が消えたら、頭上表示も一緒に消す(#157)
        if (!_target.gameObject.activeInHierarchy)
        {
            gameObject.SetActive(false);
            return;
        }
        if (_worldCamera.pixelWidth == _lastCameraPixelWidth && _worldCamera.pixelHeight == _lastCameraPixelHeight) return;

        UpdateTrackingPosition();
    }

    void UpdateTrackingPosition()
    {
        if (_target == null || _worldCamera == null) return;

        var canvasPosition = WorldToCanvasUtility.Convert(_target.position + _worldOffset, _worldCamera, _canvasRectTransform);
        ((RectTransform)transform).anchoredPosition = canvasPosition + _canvasOffset;
        _lastCameraPixelWidth = _worldCamera.pixelWidth;
        _lastCameraPixelHeight = _worldCamera.pixelHeight;
    }
}
