using System.Collections.Generic;
using UnityEngine;

public class CharactorInstance : MonoBehaviour
{
    [SerializeField] Charactor myCharactor;
    public Charactor GetCharactor() => myCharactor;
    int i = 0;
    List<(int, DamageResist)> damages = new List<(int, DamageResist)>();
    GameObject target;
    Animation animation;
    void Start()
    {
        damages = DamageProcessor.Instance.GetDamages();
        target = DamageProcessor.Instance.GetTarget();
        animation = GetComponent<Animation>();
    }
    public void StartAnimation(string animationName)
    {
        animation.Play(animationName);
    }
    public void RenderDamage()
    {
        StartCoroutine(DamageView.Instance.SingleDamage(target, damages[i].Item1));
        i++;
    }
}
