using System;
using System.Threading.Tasks;
using UnityEngine;

public class Delegates : MonoBehaviour
{
    public static Delegates Instance {get; private set;}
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

}
