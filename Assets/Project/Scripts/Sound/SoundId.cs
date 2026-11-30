// BGMの種類。値はSoundTableのアセットに保存されるので、並べ替えず末尾に足す
public enum BgmId
{
    Edit,
    Battle,
}

// SEの種類。値はSoundTable・プレハブに保存されるので、並べ替えず末尾に足す
public enum SeId
{
    None,
    CursorMove,
    Confirm,
    Cancel,
    LionRoar,
    DamageToEnemy,
    DamageToAlly,
    Heal,
    AbilityListShown,
    AbilityEnhanced,
}
