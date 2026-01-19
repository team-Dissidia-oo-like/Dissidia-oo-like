using UnityEngine;
using UnityEngine.InputSystem.Composites;
using UnityEngine.UI;

public class C_Icon : MenuAbstract
{
    [SerializeField] private string myName;
    public string getName() => myName;//他のクラスからmyNameを取得するための関数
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

            MenuManager.Instance.setName(myName);//GameMasterにmyNameを渡す関数がMenuManagerにある為、MenuManagerにmyNameを渡す
        }
    }
    public void SetDummy(string[] members)//dummyになるか否かをここで判定
    {
        foreach(string name in members)
        {
            if(myName == name)
            {
                isDummy = true; GetComponent<Image>().color = new Color(0.2f,0.2f,0.2f);//C_Iconの色を暗くする
                return;
            }
            isDummy = false; GetComponent<Image>().color = Color.white;//membersにいなかったら白くなる
        }
    }
}
