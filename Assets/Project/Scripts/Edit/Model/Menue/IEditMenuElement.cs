using R3;
using UnityEngine;

public interface IEditMenuElement
{
    EditMenuElementType _editMenuElementType {get;}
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