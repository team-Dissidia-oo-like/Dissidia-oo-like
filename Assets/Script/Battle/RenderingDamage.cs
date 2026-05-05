using UnityEngine;

public class RenderingDamage : MonoBehaviour
{
    Vector2 myUiPos;
    
    void Start()
    {
        SetUiLocalPos();
    }
    void SetUiLocalPos()
    {
        // オブジェクトのワールド座標
        Vector3 targetWorldPos = gameObject.transform.position;
        Camera targetCamera = Camera.main;

        // ワールド座標をスクリーン座標に変換する
        var targetScreenPos = targetCamera.WorldToScreenPoint(targetWorldPos);

        RectTransform canvas = GameObject.Find("Canvas9").GetComponent<RectTransform>();

        
        // スクリーン座標→UIローカル座標変換
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvas,
            targetScreenPos,
            null, // オーバーレイモードの場合はnull
            out var uiLocalPos
        );
        
        float ranX = UnityEngine.Random.Range(-20f,20f) , ranY = UnityEngine.Random.Range(-20f,20f);
        myUiPos = uiLocalPos + new Vector2(ranX,ranY);
    }


    
}
