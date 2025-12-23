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
    private int restartIndex = 0;//各Menuに変更後のCursorの初期値をここで設定
    private int saveIndex;
    public void setRestartIndex(int index) => restartIndex = index;//home以外のMenuAbstractから呼ばれる
    public void SaveIndex(int index) => saveIndex = index;//homeのMenuAbstractから呼ばれる
    public void LoadIndex() => restartIndex = saveIndex;
    public void setName(string name) => GameMaster.Instance.SetMember(restartIndex , name);//C_Iconから呼ばれる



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
            case "charactor":
                cursorObjects[1].SetActive(true);
                CursorControl.Instance.setCUrosorObj(cursorObjects[1]);

                foreach(GameObject element in gridMenus[1].row)
                {
                    element.SetActive(true);
                    menu.Add(element.GetComponent<MenuAbstract>());
                }
            break;
        }
        Debug.Log("restartIndex = "+restartIndex);
        CursorControl.Instance.setMenu(newKey,menu,restartIndex);//CursorControlに3つの変数を渡す
    }

}
