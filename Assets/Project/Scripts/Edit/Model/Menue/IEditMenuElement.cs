using UnityEngine;

public interface IEditMenuElement
{
    public void Confirmed();
}
public enum EditMenuElementType
{
    MissionFrame,
    MissionDifficulty,
    CharacterFream,
    CharacterIcon,
    EnemyFream,
    EnemyInformation,
    Submit,
    Back
}