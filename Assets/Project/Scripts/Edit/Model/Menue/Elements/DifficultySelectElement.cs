using R3;
using UnityEngine;

public class DifficultySelectElement : IEditMenuElement
{
    readonly Subject<DifficultySelectElement> _onConfirmed = new();
    public Observable<DifficultySelectElement> OnConfirmedFromDifficulty => _onConfirmed;
    public DifficultySelectElement(Difficulty difficulty, int index, EditMenuElementType editMenuElementType)
    {
        _difficulty = difficulty;
        _editMenuElementType = editMenuElementType;
        _instanceIndex = index;
        _menuType = EditMenuType.DifficultySelect;
    }
    public Difficulty _difficulty {get;}
    public EditMenuElementType _editMenuElementType {get;}
    public EditMenuType _menuType {get;}
    public int _instanceIndex {get;}
    public void Confirmed() => _onConfirmed.OnNext(this);
}
