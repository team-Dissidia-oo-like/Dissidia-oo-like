using UnityEngine;

public abstract class Effect : MonoBehaviour
{

    public string effectName;
    public string type;
    public string level;
    public int remaining;

    public abstract void TurnProgress();

}
