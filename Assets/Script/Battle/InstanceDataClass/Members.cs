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
    [SerializeField] GameObject[] i_enemies;//editerで入力する
    public List<GameObject> GetEnemies() => i_enemies.ToList();
    [SerializeField] List<GameObject> i_members = new List<GameObject>();
    public List<GameObject> GetMembers() => i_members;
    [SerializeField] GameObject test_charactor1;//test用
    void Start()
    {
        try
        {
            foreach(var playerObj in GameMaster.Instance.GetMember().ToList())//GameMasterから戦闘メンバーを連れてくる
            {
                GameObject i_member = Instantiate(playerObj);
                i_members.Add(i_member);
            }
        }
        catch
        {
            i_members.Add(Instantiate(test_charactor1));
        }
        
    }
    void AddIndex(List<GameObject> values)
    {
        for(int i = 0; i < values.Count; i++)
        {
            values[i].GetComponent<CharactorInstance>().SetId(i+1);
        }
    }
}
