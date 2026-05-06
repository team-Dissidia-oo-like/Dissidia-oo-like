using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class BattleMaster : MonoBehaviour
{
    public static BattleMaster Instance {get; private set;}
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public Func<Task> BeforeAct;
    public Func<Task> AfterAct;
    [SerializeField] List<GameObject> rowEnemies = new List<GameObject>();//インスペクターからインプット
        public List<GameObject> GetEnemies() => rowEnemies;
        public List<Charactor> GetEnemyCharactors()
        {
            List<Charactor> ans = new List<Charactor>();
            foreach(var obj in rowEnemies){ans.Add(obj.GetComponent<InstanceCharactor>().GetInstanceC());}
            return ans;
        }

    
}
