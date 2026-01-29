using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class GameMaster : MonoBehaviour
{
    //このクラスをsingletonにする
    public static GameMaster Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }



    [SerializeField]private string[] members = {"","",""};
    public void SetMember(int index , string name) => members[index] = name;
    public string[] GetMember() => members;
}
