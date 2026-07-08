using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class TurnView : MonoBehaviour
{
    public static TurnView Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    [SerializeField] RectTransform canvas;
    [SerializeField] GameObject turnIcon;
    [SerializeField] Sprite[] playerIcons;
    [SerializeField] Sprite[] enemyIcons;
    List<GameObject> i_TurnIcons = new List<GameObject>();
    public async Awaitable TurnStart(int turn)
    {
        
    }
    public async Awaitable TurnEnd()
    {
        var currentId = TurnController.Instance.currentId;
        const float duration = 0.5f;
        Sequence mySequence = DOTween.Sequence();

        CanvasGroup canvasGroup = i_TurnIcons[currentId].GetComponent<CanvasGroup>();
        RectTransform rectTransform = i_TurnIcons[currentId].GetComponent<RectTransform>();

        mySequence.Join(canvasGroup.DOFade(0f, duration));

        // 3. サイズを 1 から 1.5倍 へ（拡大）
        // イージング（Ease.OutCubic）をつけると、後半にかけて滑らかに減速して綺麗になります
        mySequence.Join(rectTransform.DOScale(1.5f, duration).SetEase(Ease.OutCubic));

        // 4. 演出が完全に終わった後の処理（オブジェクトを非アクティブにするなど）
        mySequence.OnComplete(() =>
        {
            GameObject icon = i_TurnIcons[currentId];
            //i_TurnIcons.RemoveAt(0);
            icon.SetActive(false);
        });
        await Awaitable.WaitForSecondsAsync(1.5f);
        foreach(var iconObj in i_TurnIcons)
        {
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.DOAnchorPos(new Vector2(iconRect.anchoredPosition.x - distance, iconRect.anchoredPosition.y), 0.7f);
        }
        await Awaitable.WaitForSecondsAsync(1.7f);
    }
    public void ShowList()
    {
        var debugList = new List<string>();
        foreach(var a in i_TurnIcons){debugList.Add($"{a.GetComponent<Image>().sprite.name}");}
        Debug.Log("i_turnIcon { " + $"{string.Join(" | ", debugList)}" + " }");
    }
    public async Awaitable DeleteTurnIcon(int turnListIndex)
    {
        Debug.Log($"i_turnIcon[turnListIndex] : {i_TurnIcons[turnListIndex].GetComponent<Image>().sprite.name}");

        const float duration = 0.5f;
        Sequence mySequence = DOTween.Sequence();

        CanvasGroup canvasGroup = i_TurnIcons[turnListIndex].GetComponent<CanvasGroup>();
        RectTransform rectTransform = i_TurnIcons[turnListIndex].GetComponent<RectTransform>();

        mySequence.Join(canvasGroup.DOFade(0f, duration));

        // 3. サイズを 1 から 1.5倍 へ（拡大）
        // イージング（Ease.OutCubic）をつけると、後半にかけて滑らかに減速して綺麗になります
        mySequence.Join(rectTransform.DOScale(1.5f, duration).SetEase(Ease.OutCubic));

        // 4. 演出が完全に終わった後の処理（オブジェクトを非アクティブにするなど）
        mySequence.OnComplete(() =>
        {
            GameObject icon = i_TurnIcons[turnListIndex];
            i_TurnIcons.RemoveAt(turnListIndex);
            icon.SetActive(false);
        });
        await Awaitable.WaitForSecondsAsync(1.5f);
        for(int i=0;i<i_TurnIcons.Count;i++)
        {
            if(i >= turnListIndex)
            {
                RectTransform iconRect = i_TurnIcons[i].GetComponent<RectTransform>();
                iconRect.DOAnchorPos(new Vector2(iconRect.anchoredPosition.x - distance, iconRect.anchoredPosition.y), 0.7f);
            }
        }
        await Awaitable.WaitForSecondsAsync(1.7f);
    }
    const float distance = 46;
    public async Awaitable LineupIcon(List<(Character,int)> judgedTurn)
    {
        const float startX = 500, goalX = -65, yPos = -100f, time = 0.25f;
        int i = 0;
        foreach(var turn in judgedTurn)
        {
            GameObject i_IconObj = Instantiate(turnIcon,canvas);
            i_TurnIcons.Add(i_IconObj);

            Image i_image = i_IconObj.GetComponent<Image>();
            if (turn.Item1.GetEnemy()) i_image.sprite = enemyIcons[turn.Item2];
            else i_image.sprite = playerIcons[turn.Item2];

            RectTransform i_TurnIcon = i_IconObj.GetComponent<RectTransform>();
            i_TurnIcon.anchoredPosition = new Vector2(startX, yPos);
            i_TurnIcon.DOAnchorPos(new Vector2(goalX + distance * i, yPos), time);
            i++;

            await Awaitable.WaitForSecondsAsync(0.01f);
        }
        await Awaitable.WaitForSecondsAsync(1.75f);
    }
}
