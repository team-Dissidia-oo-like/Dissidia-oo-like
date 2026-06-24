using UnityEngine;

public class ViewModel : MonoBehaviour
{
    protected Vector2 SetUiLocalPos(GameObject targetObj, RectTransform canvas)
    {
        // オブジェクトのワールド座標
        Vector3 targetWorldPos = targetObj.transform.position;
        Camera targetCamera = Camera.main;

        // ワールド座標をスクリーン座標に変換する
        var targetScreenPos = targetCamera.WorldToScreenPoint(targetWorldPos);
        //canvas = GameObject.Find("Canvas9").GetComponent<RectTransform>();

        
        // スクリーン座標→UIローカル座標変換
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvas,
            targetScreenPos,
            null, // オーバーレイモードの場合はnull
            out var uiLocalPos
        );
        
        float ranX = Random.Range(-20f,20f) , ranY = Random.Range(-20f,20f);
        return uiLocalPos + new Vector2(ranX,ranY);
    }
}
