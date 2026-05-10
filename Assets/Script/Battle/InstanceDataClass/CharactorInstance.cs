using UnityEngine;

public class CharactorInstance : MonoBehaviour
{
    [SerializeField] Charactor myCharactor;
    public Charactor GetCharactor() => myCharactor;
}
