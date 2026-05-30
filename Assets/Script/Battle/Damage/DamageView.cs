using UnityEngine;
using DG.Tweening;
using TMPro;
using System.Collections;

public class DamageView : MonoBehaviour
{
    public static DamageView Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    [SerializeField]RectTransform canvas;
    [SerializeField] GameObject damagePanel, abilityNamePanel;
    public IEnumerator ShowAbilityName(AbilityStatus abilityStatus)
    {
        TextMeshProUGUI tmp = abilityNamePanel.transform.GetChild(1).GetComponent<TextMeshProUGUI>();
        RectTransform rectTransform = abilityNamePanel.GetComponent<RectTransform>();

        tmp.text = abilityStatus.GetName();
        rectTransform.anchoredPosition = new Vector2(0, 140);

        yield return new WaitForSeconds(1.5f);

        rectTransform.anchoredPosition = new Vector2(0, 280);        
    }
    public IEnumerator SingleDamage(GameObject targetObj, int damage)
    {
        Vector2 myUiPos = SetUiLocalPos(targetObj);
        GameObject damageObj = Instantiate(damagePanel,canvas);
        RectTransform damageRect = damageObj.GetComponent<RectTransform>();
        damageRect.anchoredPosition = myUiPos;
        TextMeshProUGUI tmp = damageRect.GetComponent<TextMeshProUGUI>();
        tmp.text = damage.ToString();

        damageRect.DOAnchorPos(myUiPos + new Vector2(0,70f) , 0.07f ).SetLoops(2, LoopType.Yoyo).SetEase(Ease.InOutQuad);
        yield return new WaitForSeconds(0.5f);
        Destroy(damageObj);
    }
    Vector2 SetUiLocalPos(GameObject targetObj)
    {
        // オブジェクトのワールド座標
        Vector3 targetWorldPos = targetObj.transform.position;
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

}
