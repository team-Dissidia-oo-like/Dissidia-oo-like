using System.Collections.Generic;
using Mono.Cecil;
using Unity.VisualScripting;
using UnityEditor.Tilemaps;
using UnityEngine;

[CreateAssetMenu(fileName = "NewCharactor", menuName = "GameData/Charactor")]
public class Charactor : ScriptableObject
{
    [SerializeField] bool isEnemy = false;
    public bool GetEnemy() => isEnemy;

    [System.Serializable]
    public class Parameter
    {
    public string name;
    public int hp;
    public float attack , defense , speed , critRate , avoid;//攻撃、防御、素早さ、クリティカル率、回避率
    
    public List<ElementResist> elementResists = new List<ElementResist>();
    public List<TypeResist> typeResist = new List<TypeResist>();
    }     
    public void BeAttacked(int damage) => parameter.hp -= damage;
    
    [SerializeField] Parameter parameter;
    public Parameter GetParameter() => parameter;
    
    [SerializeField] List<GameObject> abilities = new List<GameObject>();
    public List<GameObject> GetAbilities() => abilities;
    

    [SerializeField] Effect[] status = new Effect[10]; 
    public Effect[] GetStatus() => status;
}
