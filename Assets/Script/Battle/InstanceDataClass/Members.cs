using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Members : MonoBehaviour
{
    public static Members Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    [SerializeField] GameObject[] enemies;//editerで入力する
    public List<GameObject> GetEnemies() => enemies.ToList();
    [SerializeField] List<GameObject> members = new List<GameObject>();
    public List<GameObject> GetMembers() => members;
    [SerializeField] GameObject test_charactor1;//test用
    void Start()
    {
        try
        {
            members = GameMaster.Instance.GetMember().ToList();//GameMasterから戦闘メンバーを連れてくる
        }
        catch
        {
            members.Add(test_charactor1);
        }
    }
}
