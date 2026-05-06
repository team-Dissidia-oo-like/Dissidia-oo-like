using TMPro;
using UnityEngine;
using DG.Tweening;
using System.Collections;

public class InstanceCharactor : MonoBehaviour
{
    [SerializeField] Charactor myCharactor;
    public Charactor GetInstanceC() => myCharactor;


    [SerializeField]RectTransform canvas;
    [SerializeField] GameObject tmpObj;
    Vector2 SetUiLocalPos()
    {
        // オブジェクトのワールド座標
        Vector3 targetWorldPos = gameObject.transform.position;
        Camera targetCamera = Camera.main;

        // ワールド座標をスクリーン座標に変換する
        var targetScreenPos = targetCamera.WorldToScreenPoint(targetWorldPos);
        Debug.Log(canvas.lossyScale);
        //canvas = GameObject.Find("Canvas9").GetComponent<RectTransform>();

        
        // スクリーン座標→UIローカル座標変換
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvas,
            targetScreenPos,
            null, // オーバーレイモードの場合はnull
            out var uiLocalPos
        );
        
        float ranX = UnityEngine.Random.Range(-20f,20f) , ranY = UnityEngine.Random.Range(-20f,20f);
        return uiLocalPos + new Vector2(ranX,ranY);
    }

    public IEnumerator WriteDamage(int damage)
    {
        Vector2 myUiPos = SetUiLocalPos();
        GameObject damageObj = Instantiate(tmpObj,canvas);
        RectTransform damageRect = damageObj.GetComponent<RectTransform>();
        damageRect.anchoredPosition = myUiPos;
        TextMeshProUGUI tmp = damageRect.GetComponent<TextMeshProUGUI>();
        tmp.text = damage.ToString();

        damageRect.DOAnchorPos(myUiPos + new Vector2(0,70f) , 0.07f ).SetLoops(2, LoopType.Yoyo).SetEase(Ease.InOutQuad);
        yield return new WaitForSeconds(0.5f);
        Destroy(damageObj);
    }
    public IEnumerator WriteTotalDmage(int damage)
    {
        Vector2 myUiPos = SetUiLocalPos();
        GameObject damageObj = Instantiate(tmpObj,canvas);
        RectTransform damageRect = damageObj.GetComponent<RectTransform>();
        damageRect.anchoredPosition = myUiPos;
        TextMeshProUGUI tmp = damageRect.GetComponent<TextMeshProUGUI>();
        tmp.text = "TotalDamage \n"+damage.ToString();

        yield return new WaitForSeconds(3f);
        Destroy(damageObj);
    }
    
}
