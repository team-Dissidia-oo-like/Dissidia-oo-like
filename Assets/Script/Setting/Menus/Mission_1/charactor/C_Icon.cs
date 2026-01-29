using UnityEngine;
using UnityEngine.InputSystem.Composites;
using UnityEngine.UI;

public class C_Icon : MenuAbstract
{
    [SerializeField] private Charactor myCharactor;
    public Charactor getMyCharactor() => myCharactor;//他のクラスからmyCharactorを取得するための関数
    private bool isDummy = false;
    public override void Select()
    {
        if (isDummy)
        {
            Debug.Log("isDummy");
        }
        else
        {
            CM_Key.Instance.changeKey("home");//Keyを変更

            MenuManager.Instance.setCharactor(myCharactor);//GameMasterにmyNameを渡す関数がMenuManagerにある為、MenuManagerにmyNameを渡す
        }
    }
    public void SetDummy(Charactor[] members)//dummyになるか否かをここで判定
    {
        foreach(Charactor charactor in members)
        {
            if(myCharactor == charactor)
            {
                isDummy = true; GetComponent<Image>().color = new Color(0.2f,0.2f,0.2f);//C_Iconの色を暗くする
                return;
            }
            isDummy = false; GetComponent<Image>().color = Color.white;//membersにいなかったら白くなる
        }
    }
}
