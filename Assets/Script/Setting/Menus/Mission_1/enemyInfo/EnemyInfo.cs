using UnityEngine;

public class EnemyInfo : MenuAbstract
{
    [SerializeField] private float margin = 30f;
    private RectTransform rectTransform;
    private bool isOver = false;//ここの初期値は検討の余地あり
    public void SetPosition()//MenuManagerから呼ばれる
    {
        rectTransform = GetComponent<RectTransform>();

        if(rectTransform.sizeDelta.y > 390)
        {
            isOver = true;
            rectTransform.anchoredPosition = new Vector2(0,(rectTransform.sizeDelta.y/2 + margin)*-1);//RectTransformのHeightの値÷2をマイナスにしてY座標にする
        }
        else
        {
            isOver = false;
            rectTransform.anchoredPosition = new Vector2(0,-225);//カメラに映る範囲の縦の長さが450なので、その半分の-225の座標に移動
        }

        CursorControl.Instance.setOver(isOver);
        CursorControl.Instance.setEnemyInfo(rectTransform,margin);
    }
    public override void Select()
    {
        
    }

}
