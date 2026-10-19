using TMPro;
using UnityEngine;

// アビリティの詳細説明を表示する吹き出しウィンドウ。シーンにあらかじめ1つだけ配置しておき、
// BattleMenu_ParentViewがSetActiveで表示/非表示を切り替え、選択中のアビリティパネルの位置へ動かす(Instantiate/Destroyはしない)。
// 吹き出しのしっぽ(パネルを指す三角)は子の画像として持たせ、RectTransformのpivotをしっぽの付け根(右端中央)に置く前提とする。
// 本体が画面(親Canvas)からはみ出す位置になる場合は本体だけを画面内へ押し戻し、しっぽは元の位置(パネル)を指したままにする。
public class AbilityDetail_ChildView : MonoBehaviour
{
    [SerializeField] TMP_Text _descriptionText; // 説明文(AbilityDataAsset.Description)を表示するテキスト
    [SerializeField] RectTransform _tail; // しっぽの画像。本体を押し戻した分だけ逆向きにずらし、パネルを指し続けさせる
    [SerializeField] float _screenMargin = 8f; // 画面端から最低限空ける余白(親Canvasの単位)
    [SerializeField] float _tailEdgeMargin = 16f; // しっぽを本体の上下端にどこまで寄せてよいか(本体の角からの距離)

    public RectTransform RectTransform => (RectTransform)transform;

    public void Setup(AbilityDataAsset ability)
    {
        _descriptionText.text = ability.Description;
    }

    // しっぽの付け根(pivot)をtargetWorldPositionからoffset(親の単位)だけずらした位置に置き、画面内に収まるよう本体を押し戻す
    public void PointTo(Vector3 targetWorldPosition, Vector2 offset)
    {
        var rect = RectTransform;
        rect.position = targetWorldPosition;
        rect.anchoredPosition += offset;

        var shift = CalculateShiftIntoParent(rect);
        rect.localPosition += (Vector3)shift;

        // 本体を上下に押し戻した分、しっぽを逆に動かして元の高さを指させる。ただし本体からは外れないようにする
        float tailLimit = Mathf.Max(0f, rect.rect.height / 2f - _tailEdgeMargin);
        _tail.anchoredPosition = new Vector2(_tail.anchoredPosition.x, Mathf.Clamp(-shift.y, -tailLimit, tailLimit));
    }

    // 本体の矩形が親の矩形(余白込み)からはみ出している量を、押し戻すための移動量として返す
    Vector2 CalculateShiftIntoParent(RectTransform rect)
    {
        if (rect.parent is not RectTransform parent) return Vector2.zero;

        var parentRect = parent.rect;
        var min = (Vector2)rect.localPosition + rect.rect.min;
        var max = (Vector2)rect.localPosition + rect.rect.max;

        return new Vector2(
            ShiftAxis(min.x, max.x, parentRect.xMin + _screenMargin, parentRect.xMax - _screenMargin),
            ShiftAxis(min.y, max.y, parentRect.yMin + _screenMargin, parentRect.yMax - _screenMargin));
    }

    // 1軸ぶんの押し戻し量。はみ出していなければ0、収まりきらない大きさなら下端/左端を優先して合わせる
    static float ShiftAxis(float min, float max, float limitMin, float limitMax)
    {
        if (max > limitMax) return Mathf.Max(limitMax - max, limitMin - min);
        if (min < limitMin) return limitMin - min;
        return 0f;
    }
}
