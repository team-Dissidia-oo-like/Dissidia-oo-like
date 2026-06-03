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
        [ home , charactor , enemyInfo_2 , enemyInfo_3 , enemyInfo_4 ]

        ※ enemyInfo_i の番号は、配列から取得する際のIndex番号と合わせている
    */

    [SerializeField] private List<GameObject> cursorObjects = new List<GameObject>();

    /* 【cursorObjects のIndex対応表】
        [ home , charactor , enemyInfo ]
    */
    private int restartIndex = 0;//各Menuに変更後のCursorの初期値をここで設定
    private int saveIndex;
    private int enemyId = 0;//3,4,5のどれかになる（それ以外にはならない）
    public void setRestartIndex(int index) => restartIndex = index;//home以外のMenuAbstractから呼ばれる

    //【メモ】CM_Keyで、homeからKeyが変更された際のcursorIndexの初期値を全て１にする処理をしている。

    public void SaveIndex(int index) => saveIndex = index;// "homeの" MenuAbstractから呼ばれる
    public void LoadIndex() => restartIndex = saveIndex;// somethingKey からhomeに戻るときに CM_Key から呼ばれる
    public void setCharactor(GameObject charactor) => GameMaster.Instance.SetMember(restartIndex , charactor);//C_Iconから呼ばれる
    public void setEnemyID(int newId) => enemyId = newId;//E_Iconから呼ばれる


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
            case "enemyInfo":
                cursorObjects[2].SetActive(true);//cursorはenemyInfoに関係なく共通のオブジェクトを使用する
                CursorControl.Instance.setCUrosorObj(cursorObjects[2]);

                foreach(GameObject element in gridMenus[ enemyId - 1 ].row)//enemyIdは 3,4,5 のどれかであるため、-1してgridMenus[2～4]を呼び出している
                {
                    element.SetActive(true);
                    menu.Add(element.GetComponent<MenuAbstract>());
                }
                gridMenus[ enemyId - 1 ].row[1].GetComponent<EnemyInfo>().SetPosition();//GameObjectを表示すると同時に座標を初期化する

            break;
        }

        CursorControl.Instance.setMenu(newKey,menu,restartIndex);//CursorControlに3つの変数を渡す
    }

}
