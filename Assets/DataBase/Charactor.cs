using System.Collections.Generic;
using UnityEngine;

public class Charactor : MonoBehaviour
{
    //このクラスをsingletonにする
    public static Charactor Instance {get; private set;}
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

    [System.Serializable]
    public class Parameter
    {
        string name;
        int hp;
        float attack;
        float defense;
        float speed;
        float criticalProbability;//クリティカル率
        float avoid;//回避
        Dictionary<string,float> resistance = new Dictionary<string, float>()//属性耐性(多すぎィ！)
        {
            ["fire"] = 0,
            ["ice"] = 0,
            ["thunder"] = 0,
            ["wind"] = 0,
            ["soil"] = 0,
            ["light"] = 0,
            ["darkness"] = 0
        };
    }
}
