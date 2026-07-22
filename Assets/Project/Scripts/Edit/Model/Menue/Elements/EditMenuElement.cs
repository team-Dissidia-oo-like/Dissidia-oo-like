using UnityEngine;

public abstract class EditMenuElement
{
    public abstract void Confirmed();
    public EditMenuElementType _elementType;
}
public enum EditMenuElementType
{
    CharacterFream,
    CharacterIcon,
    EnemyFream,
    EnemyInformation,
    Submit,
    Back
}