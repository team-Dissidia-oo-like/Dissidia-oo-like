using R3;

public class CharacterSelectElement : IEditMenuElement
{
    readonly Subject<CharacterSelectElement> _onConfirmed = new();
    public Observable<CharacterSelectElement> OnConfirmedFromCharacterSelect => _onConfirmed;
    public CharacterSelectElement(EditMenuElementType editMenuElementType, EditMenuType editMenuType, int index, PlayerDataAsset playerDataAsset = null)
    {
        _editMenuElementType = editMenuElementType;
        _menuType = editMenuType;
        _instanceIndex = index;
        if(playerDataAsset != null) _playerData = playerDataAsset;
    }
    public EditMenuElementType _editMenuElementType {get;}
    public EditMenuType _menuType {get;}
    public int _instanceIndex {get;}
    public PlayerDataAsset _playerData = null;
    public void Confirmed() => _onConfirmed.OnNext(this);
}
