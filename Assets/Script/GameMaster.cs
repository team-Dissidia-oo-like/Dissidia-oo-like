using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.TextCore.Text;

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



    [SerializeField]private GameObject[] members = new GameObject[3];
    public void SetMember(int index , GameObject c) => members[index] = c;
    public GameObject[] GetMember() => members;


    [SerializeField]private int memberIndex;
    public void SetMemInd(int i) => memberIndex = i;
    public int GetMemInd() => memberIndex;





}
