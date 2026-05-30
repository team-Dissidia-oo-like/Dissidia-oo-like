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
    public async Awaitable StartTurn(int turn)
    {
        
    }
    public async Awaitable LineupIcon(List<(Charactor,int)> judgedTurn)
    {
        const float startX = 500, goalX = -65, yPos = -100f, distance = 46, time = 0.25f;
        int i = 0;
        foreach(var turn in judgedTurn)
        {
            GameObject i_IconObj = Instantiate(turnIcon,canvas);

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
