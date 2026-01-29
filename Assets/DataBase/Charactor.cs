using System.Collections.Generic;
using UnityEngine;

public class Charactor : MonoBehaviour
{
    [System.Serializable]
    public class Parameter
    {
    public string name;
    public int hp;
    public float attack , defense , speed , criticalProbability , avoid;//攻撃、防御、素早さ、クリティカル率、回避率
    public Dictionary<string,float> elementResist = new Dictionary<string, float>()//属性耐性(多すぎィ！)
    {
        ["fire"] = 0,
        ["ice"] = 0,
        ["thunder"] = 0,
        ["wind"] = 0,
        ["soil"] = 0,
        ["light"] = 0,
        ["darkness"] = 0
    };
    
    public Dictionary<string,float> physicsResist = new Dictionary<string, float>()
    {
        ["nearPhysics"] = 0,
        ["farPhysics"] = 0,
        ["magic"] = 0
    };
    }     
    
    [SerializeField] Parameter parameter;
    [SerializeField] List<Ability> abilities = new List<Ability>();
    [SerializeField] Effect[] status = new Effect[10]; 

}
