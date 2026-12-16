using R3;

public class CharacterSelectElement : IEditMenuElement
{
    readonly Subject<CharacterSelectElement> _onConfirmed = new();
    public Observable<CharacterSelectElement> OnConfirmedFromCharacterSelect => _onConfirmed;
    public CharacterSelectElement(EditMenuElementType editMenuElementType, int index, PlayerDataAsset playerDataAsset = null, bool isAlreadySelected = false)
    {
        _editMenuElementType = editMenuElementType;
        _menuType = EditMenuType.CharacterSelect;
        _instanceIndex = index;
        _isAlreadySelected = isAlreadySelected;
        if(playerDataAsset != null) _playerData = playerDataAsset;
    }
    public EditMenuElementType _editMenuElementType {get;}
    public EditMenuType _menuType {get;}
    public int _instanceIndex {get;}
    public PlayerDataAsset _playerData = null;
    //自分以外のSlotに既に割り当て済みかどうか。trueの場合は選択不可としてグレーアウトする
    public bool _isAlreadySelected {get;}
    public void Confirmed() => _onConfirmed.OnNext(this);
}
