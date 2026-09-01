using UnityEngine;

// ワールド座標をCanvasのローカル座標に変換する共通処理。
// 3Dオブジェクトの位置をUIに反映する箇所(頭上ステータス表示・ダメージポップアップ等)で使い回す。
public static class WorldToCanvasUtility
{
    public static Vector2 Convert(Vector3 worldPosition, Camera worldCamera, RectTransform canvasRectTransform)
    {
        var screenPoint = worldCamera.WorldToScreenPoint(worldPosition);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRectTransform, screenPoint, null, out var localPoint);
        return localPoint;
    }
}
