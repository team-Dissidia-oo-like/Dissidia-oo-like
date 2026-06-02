using System.Collections.Generic;
using UnityEngine;

public class CharactorInstance : MonoBehaviour
{
    [SerializeField] Charactor myCharactor;
    public Charactor GetCharactor() => myCharactor;
    int i = 0;
    List<(int, DamageResist)> damages = new List<(int, DamageResist)>();
    GameObject target;
    Animator animator;
    void Start()
    {
        animator = GetComponent<Animator>();
    }
    public void StartAnimation(string animationName)
    {
        animator.Play(animationName);
    }
    public void RenderDamage()
    {
        Debug.Log($"i = {i}");
        target = DamageProcessor.Instance.GetTarget();
        damages = DamageProcessor.Instance.GetDamages();
        StartCoroutine(DamageView.Instance.SingleDamage(target, damages[i].Item1));
        i++;
    }
}
