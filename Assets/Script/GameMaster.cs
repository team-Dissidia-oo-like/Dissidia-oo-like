using UnityEngine;

public class GameMaster : MonoBehaviour
{
    //このクラスをsingletonにする
    public static GameMaster Instance {get; private set;}
    private void Awake()//singleton処理
    {
        // 1. 垂直同期（V-Sync）をオフにする
        QualitySettings.vSyncCount = 0;

        // 2. 目的のターゲットフレームレートを設定する（例: 60 FPS）
        Application.targetFrameRate = 60;

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }



    [SerializeField]private GameObject[] members = new GameObject[3];
    public void SetMember(int index , GameObject c) => members[index] = c;
    public GameObject[] GetMember() => members;


    [SerializeField]private int memberIndex;
    public void SetMemInd(int i) => memberIndex = i;
    public int GetMemInd() => memberIndex;





}
