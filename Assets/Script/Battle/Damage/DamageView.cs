using UnityEngine;
using DG.Tweening;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class DamageView : ViewModel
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

        AbilityView.Instance.SetTarget(false);

        yield return new WaitForSeconds(2);

        rectTransform.anchoredPosition = new Vector2(0, 280);        
    }
    public IEnumerator SingleDamage(GameObject targetObj, (int, DamageResist) damage)
    {
        float ranX = Random.Range(-20f,20f) , ranY = Random.Range(-20f,20f);
        Vector2 myUiPos = SetUiLocalPos(targetObj, canvas) + new Vector2(ranX, ranY);
        GameObject damageObj = Instantiate(damagePanel,canvas);
        RectTransform damageRect = damageObj.GetComponent<RectTransform>();
        damageRect.anchoredPosition = myUiPos;
        TextMeshProUGUI tmp = damageRect.GetComponent<TextMeshProUGUI>();
        if(damage.Item2 == DamageResist.Normal)tmp.text = $"{damage.Item1}";
        else tmp.text = $"{damage.Item2}\n{damage.Item1}";

        damageRect.DOAnchorPos(myUiPos + new Vector2(0,70f) , 0.07f ).SetLoops(2, LoopType.Yoyo).SetEase(Ease.InOutQuad);
        yield return new WaitForSeconds(0.75f);
        Destroy(damageObj);
    }

    public IEnumerator TotalDamage(GameObject targetObj, List<int> damages)
    {
        float ranX = Random.Range(-20f,20f) , ranY = Random.Range(-20f,20f);
        Vector2 myUiPos = SetUiLocalPos(targetObj, canvas) + new Vector2(ranX, ranY);
        GameObject damageObj = Instantiate(damagePanel,canvas);
        RectTransform damageRect = damageObj.GetComponent<RectTransform>();
        damageRect.anchoredPosition = myUiPos;
        TextMeshProUGUI tmp = damageRect.GetComponent<TextMeshProUGUI>();
        tmp.text = $"Total Damage\n{damages.Sum()}";

        yield return new WaitForSeconds(2.5f);
        Destroy(damageObj);

        yield return new WaitForSeconds(1);
        TurnController.Instance.TurnEnd();
    }
}
