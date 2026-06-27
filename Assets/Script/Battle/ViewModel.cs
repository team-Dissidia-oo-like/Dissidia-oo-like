using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class ViewModel : MonoBehaviour
{
    protected List<GameObject> enemiesObj {get;private set;}
    void Start()
    {
        enemiesObj = new List<GameObject>(Members.Instance.GetEnemies());
    }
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
        
        
        return uiLocalPos;
    }
}
