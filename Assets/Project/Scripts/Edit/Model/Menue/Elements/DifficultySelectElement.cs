using R3;
using UnityEngine;

public class DifficultySelectElement : IEditMenuElement
{
    readonly Subject<Difficulty> _onConfirmed = new();
    public Observable<Difficulty> OnConfirmedFromDifficulty => _onConfirmed;
    public DifficultySelectElement(Difficulty difficulty, EditMenuElementType editMenuElementType)
    {
        _difficulty = difficulty;
        _editMenuElementType = editMenuElementType;
    }
    Difficulty _difficulty;
    public EditMenuElementType _editMenuElementType {get;}
    public void Confirmed() => _onConfirmed.OnNext(_difficulty);
}
