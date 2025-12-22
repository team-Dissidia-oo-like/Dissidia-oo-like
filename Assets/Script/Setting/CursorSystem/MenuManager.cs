using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class MenuManager : MonoBehaviour
{
    //このクラスをsingletonにする
    public static MenuManager Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }



    [System.Serializable]
    public class MenuRow//ここでinspectorで編集できる2次元リストを実現している
    {
        public List<GameObject> row;
    }
    public List<MenuRow> gridMenus;

    /* 【gridMenusのindexに対応するKey一覧】
        [ home , charactor , enemyInfo ]
    */

    [SerializeField] private List<GameObject> cursorObjects = new List<GameObject>();

    /* 【cursorObjects のIndex対応表】
        [ home , charactor , enemyInfo ]
    */
    private int memberIndex = 0;//各Menuに変更後のCursorの初期値をここで設定
    public void setFirstIndex(int index) => memberIndex = index;//CM_Keyから呼ばれる
    public void setName(string name) => GameMaster.Instance.SetMember(memberIndex , name);//C_Iconから呼ばれる



    public void updateKey(string newKey)//CM_Keyから呼ばれる
    {
        List<MenuAbstract> menu = new List<MenuAbstract>();



        foreach(MenuRow menuRow in gridMenus)//全てのmenuObjectを非表示にする
        {
            foreach(GameObject menuObj in menuRow.row)
            {
                menuObj.SetActive(false);
            }
        }
        foreach(GameObject cursorObj in cursorObjects)//全てのcursorObjectを非表示にする
        {
            cursorObj.SetActive(false);
        }



        switch (newKey)
        {
            case "home":
                cursorObjects[0].SetActive(true);//homeCursorのみを表示
                CursorControl.Instance.setCUrosorObj(cursorObjects[0]);//cursorObjを渡す

                foreach(GameObject element in gridMenus[0].row)//homeを構成するGameObjectのみを表示
                {
                    element.SetActive(true);
                    menu.Add(element.GetComponent<MenuAbstract>());
                }
            break;
        }

        CursorControl.Instance.setMenu(newKey,menu,memberIndex);//CursorControlに3つの変数を渡す
    }

}
