using UnityEngine;
using UnityEngine.InputSystem;

public class Controller : MonoBehaviour
{
    public static Controller Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void OnMove(InputValue value)
    {
        Vector2 axis = value.Get<Vector2>();
    }
    private float target = 0;
        public float GetTarget() => target;
    void OnTarget(InputValue value)
    {
        target += value.Get<float>();//intだとエラーでます

        if(target < 0)target = 1; 
        if(target > TurnMnager.Instance.GetEnemies().Count)target = 0;

        Debug.Log(target);
    }

}
