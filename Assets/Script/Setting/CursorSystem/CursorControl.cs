using System;
using System.Collections.Generic;
using System.Data.Common;
using Microsoft.Unity.VisualStudio.Editor;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class CursorControl : MonoBehaviour
{
    //このクラスをsingletonにする
    public static CursorControl Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }



    public int cursorIndex = 0;



    [SerializeField] private List<MenuAbstract> menu = new List<MenuAbstract>();
    private string moveKey;



    float movePos = 10f;



    private bool isUp = false , isDown = false , isRight = false , isLeft = false;



    private bool isOver = false;
    public void setOver(bool f) => isOver = f;//EnemyInfoから呼ばれる

    private Vector2 axis;
    private int upFrame = 0 , downFrame = 0;
    private bool isUpHold = false , isDownHold = false;


    void OnMove(InputValue value)//ユーザーの入力を受け取る
    {
        axis = value.Get<Vector2>();

        if(axis == Vector2.left && isLeft == false)isLeft = true;
        else if(axis == Vector2.right && isRight == false)isRight = true;

        else//ニュートラルになったら両方Falseにする
        {
            isLeft = false;
            isRight = false;
        }

        if(axis == Vector2.down  && isDown == false)isDown = true;
        else if(axis == Vector2.up && isUp == false)isUp = true;

        else//ニュートラルになったら両方Falseにする
        {
            isDown = false;
            isUp = false;
        }
    }
    void OnFire()
    {
        menu[cursorIndex].Select();
    }


    private int row = 0;
    [SerializeField]private const int changeRow = 3;
    private void Update()
    {
        int oldCurosr = cursorIndex;
        int maxIndex = menu.Count;//countは1から数えるので1を引く
        switch (moveKey)
        {
            case "home":
                if(isRight)
                {
                    cursorIndex++;
                    isRight = false;
                }
                else if(isLeft)
                {
                    cursorIndex--;
                    isLeft = false;
                }
                else if(isUp)
                {
                    cursorIndex--;
                    isUp = false;
                }
                else if (isDown)
                {
                    cursorIndex++;
                    isDown = false;
                }
            break;

            case "charactor":
                if (isLeft)
                {
                    if (cursorIndex != changeRow * row + 1 || cursorIndex == 1)cursorIndex--;
                    isLeft = false;
                }
                else if(isRight)
                {
                    if (cursorIndex % changeRow != 0 || cursorIndex == 0)cursorIndex++;
                    isRight = false;
                }
                
                else if(cursorIndex == 0)
                {
                    return;
                }
                else if (isUp)
                {
                    if(row > 0)row--;
                    cursorIndex -= changeRow;
                    isUp = false;
                }
                else if (isDown)
                {
                    if(row < (maxIndex-2) / changeRow)row++;
                    cursorIndex += changeRow;
                    isDown = false;
                }
            break;

            case "enemyInfo"://enemyInfoのObjectの上下移動だけは、このスコープで処理する

                int holdFrame = 60;//長押しと判定するframe数

                getHold();//上下キーの長押しを判定＆取得

                if(isOver && cursorIndex == 1)//上下キー及び長押しの処理
                {

                    if(enemyInfo.anchoredPosition.y < radius - 450 + margin)//450はカメラから見切れる閾値となる座標（Center Topの相対座標）
                    {
                        if(isUpHold)enemyInfo.anchoredPosition += new Vector2(0,movePos/5);//GameObjectを上方向へ連続移動
                        else if(isUp)
                        {
                            enemyInfo.anchoredPosition += new Vector2(0,movePos);//GameObjectを上に一回移動
                            isUp = false; 
                        }
                    }
                    else if(isUp || isUpHold)enemyInfo.anchoredPosition = new Vector2(0,(radius - 450) + margin);

                    if(enemyInfo.anchoredPosition.y > -1*(radius + margin))
                    {
                        if(isDownHold)enemyInfo.anchoredPosition -= new Vector2(0,movePos/5);//GameObjectを下方向へ連続移動    
                        else if (isDown)
                        {
                            enemyInfo.anchoredPosition -= new Vector2(0,movePos);//GameObjectを下に一回移動
                            isDown = false;
                        }
                    }
                    else if(isDown || isDownHold) enemyInfo.anchoredPosition = new Vector2(0,-1*(radius + margin));
                }
                if(isLeft){cursorIndex--; isLeft = false;}
                else if(isRight){cursorIndex++; isRight = false;}


                void getHold()
                {
                    if(axis.y > 0 && cursorIndex == 1)
                    {
                        upFrame++;
                        if(upFrame > holdFrame)isUpHold = true;
                    }
                    else {upFrame = 0; isUpHold = false;}

                    if(axis.y < 0 && cursorIndex == 1)
                    {
                        downFrame++;
                        if(downFrame > holdFrame)isDownHold = true;
                    }
                    else {downFrame = 0; isDownHold = false;}
                }
                
            break;


        }

        if(cursorIndex < 0)cursorIndex = 0;
        if(cursorIndex >= maxIndex)cursorIndex = maxIndex-1;
        if(cursorIndex != oldCurosr)UpdateCursor();//indexが更新されたら発火
    }
    

    private void UpdateCursor()
    {
        int i = 0;
        foreach(MenuAbstract menuElement in menu)
        {
            if(cursorIndex == i)
            {
                cRect.anchoredPosition = menuElement.GetComponent<RectTransform>().anchoredPosition;

                if(moveKey == "enemyInfo")//EnemyInfoにカーソルがあっている時のみ、CursorObjを非表示にする
                {
                    if( cursorIndex == 0 )
                    {
                        cursorObj.SetActive(true);
                        cRect.anchoredPosition += new Vector2(0,-225);//menuElement[cursorIndex]の座標の原点がcursorObjと違うため、矯正する
                    }
                    else cursorObj.SetActive(false);
                }
                break;
            }
            i++;
        }
    }
    public void setMenu(string key , List<MenuAbstract> newMenu , int firstIndex)//MenuManagerから呼び出す
    {
        moveKey = key;//Keyを更新

        menu = new List<MenuAbstract>();//リストを初期化

        foreach(MenuAbstract menuAbstract in newMenu)//menuを更新
        {
            menu.Add(menuAbstract);
        }
        cursorIndex = firstIndex;//Indexの初期値を設定

        UpdateCursor();//UIの更新
    }



    private RectTransform enemyInfo;
    private float radius , margin;
    public void setEnemyInfo(RectTransform rect , float m)//EnemyInfoから呼び出す
    {
        enemyInfo = rect;
        radius = rect.sizeDelta.y / 2;//半径を取得
        margin = m;//余白の長さを取得
    }
    private GameObject cursorObj; RectTransform cRect;
    public void setCUrosorObj(GameObject newObj)//MenuManagerから呼び出す
    {
        cursorObj = newObj;
        cRect = cursorObj.GetComponent<RectTransform>();
    }
}
