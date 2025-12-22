using UnityEngine;

public class CM_Key : MonoBehaviour
{
    //このクラスをsingletonにする
    public static CM_Key Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }



    void Start()
    {
        changeKey("home");//最初にhomeを呼び出す
    }
    private string cm_Key = null;
    public void changeKey(string newKey)//MenuAbstractを継承するクラスから呼ばれる
    {
        if(cm_Key == "home")setIconIndex(iconIndex);//homeから移動した際はindexを保存する
        cm_Key = newKey;

        MenuManager.Instance.updateKey(cm_Key);
    }
    public string getKey() => cm_Key;//他のクラスから現在のKeyを取得するには、この関数を呼ぶ
    



    private int iconIndex = 0;

    //注意‼　changeKey()より先に呼ぶ必要あり
    public void saveIndex(int newIconIndex) => iconIndex = newIconIndex;//主にhomeのMenuAbstractを継承するクラスから呼ばれる



    private void setIconIndex(int newIndex) => MenuManager.Instance.setFirstIndex(newIndex);//indexの初期値をMenuManagerに渡す

}
