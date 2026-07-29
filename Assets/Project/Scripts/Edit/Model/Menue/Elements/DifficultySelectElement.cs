using R3;
using UnityEngine;

public class DifficultySelectElement : IEditMenuElement
{
    readonly Subject<DifficultySelectElement> _onConfirmed = new();
    public Observable<DifficultySelectElement> OnConfirmedFromDifficulty => _onConfirmed;
    public DifficultySelectElement(Difficulty difficulty, EditMenuElementType editMenuElementType)
    {
        _difficulty = difficulty;
        _editMenuElementType = editMenuElementType;
    }
    public Difficulty _difficulty {get;}
    public EditMenuElementType _editMenuElementType {get;}
    public void Confirmed() => _onConfirmed.OnNext(this);
}
