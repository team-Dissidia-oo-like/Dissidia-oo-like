using System.Collections.Generic;
using System.Data.Common;
using Microsoft.Unity.VisualStudio.Editor;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class CursorControl : MonoBehaviour
{
    public int cursorIndex = 0;
    private GameObject cursorObj; RectTransform cRect;
    private List<MenuAbstract> menu = new List<MenuAbstract>();
    private string moveKey;
    [SerializeField] float movePos;
    void Start()
    {
        cRect = cursorObj.GetComponent<RectTransform>();
    }
    private bool isUp = false , isDown = false;
    void OnMove(InputValue value)//ユーザーの入力を受け取る
    {
        Vector2 axis = value.Get<Vector2>();
        int oldCursor = cursorIndex;
        int maxCursor = menu.Count-1;//indexに使うので、ここで1引いておく

        switch(moveKey)//Keyに応じてCursorIndexの増減値を変える
        {
            case "home":
                if(axis.x > 0)cursorIndex++;
                else if(axis.x < 0)cursorIndex--;

                if(axis.y > 0)cursorIndex++;
                else if(axis.y < 0)cursorIndex--;

                if(cursorIndex > maxCursor)cursorIndex = maxCursor;
            break;

            default:
                Debug.Log("moveKeyが無いよ");
            break;
        }
        if(cursorIndex != oldCursor)UpdteCursor();
    }
    private RectTransform enemyInfo;
    public void setEnemyInfo(GameObject infoObj)
    {
        enemyInfo = infoObj.GetComponent<RectTransform>();
    }
    private void Update()
    {
        //メモ　OnMove()の値は、整形してUpdate()で処理した方がいいような気がしてきた…
    }
    private void UpdteCursor()
    {
        int i = 0;
        foreach(MenuAbstract menuElement in menu)
        {
            if(cursorIndex == i)
            {
                cRect.anchoredPosition = menuElement.GetComponent<RectTransform>().anchoredPosition;
                break;
            }
            i++;
        }
    }
    public void setMenu(string key , List<GameObject> newMenu , int firstIndex)
    {
        moveKey = key;//Keyを更新
        foreach(GameObject menuObj in newMenu)//menuを更新
        {
            MenuAbstract menuAbstract = menuObj.GetComponent<MenuAbstract>();
            menu.Add(menuAbstract);
        }
        cursorIndex = firstIndex;//Indexの初期値を設定
    }
}
