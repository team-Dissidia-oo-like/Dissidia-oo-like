using R3;
using UnityEngine;

public interface IEditMenuElement
{
    EditMenuElementType _editMenuElementType {get;}
    EditMenuType _menuType {get;}
    int _instanceIndex {get;}
    void Confirmed();
}
public enum EditMenuElementType
{
    MissionFrame,
    MissionDifficulty,
    CharacterFream,
    Character,
    EnemyFream,
    EnemyInformation,
    Submit,
    Back
}