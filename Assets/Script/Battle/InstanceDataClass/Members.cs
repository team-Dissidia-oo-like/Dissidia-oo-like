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
    [SerializeField] List<GameObject> i_enemies;//editerで入力する
    public List<GameObject> GetEnemies() => i_enemies;
    //public void RemoveEnemies(int i) => i_enemies.RemoveAt(i);
    [SerializeField] List<GameObject> i_members = new List<GameObject>();
    public List<GameObject> GetMembers() => i_members;
    //public void RemoveMembers(int i) => i_members.RemoveAt(i);
    [SerializeField] GameObject[] test_characters;//test用
    [SerializeField] List<GameObject> HPObjects = new List<GameObject>();//{1, 2, 3}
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
            foreach(var test_obj in test_characters)
            i_members.Add(Instantiate(test_obj));
        }
        AddIndex(i_members);
        for (int i=i_members.Count;i<HPObjects.Count;i++)
        {
            Destroy(HPObjects[i]);
        }
        HPObjects.RemoveRange(i_members.Count, HPObjects.Count - i_members.Count);//HPobjects の i_members.Count 番目以降の要素を全て削除

        AddIndex(i_enemies);
    }
    void AddIndex(List<GameObject> values)
    {
        for(int i = 0; i < values.Count; i++)
        {
            var characterInstance = values[i].GetComponent<CharacterInstance>();
            characterInstance.SetId(i);
            if (!characterInstance.GetMyCharacter().GetEnemy())
            {
                HPObjects[i].GetComponent<HPInstance>().SetContext(characterInstance);
                characterInstance.SetMyHPObject(HPObjects[i]);
            }
        }
    }
}
