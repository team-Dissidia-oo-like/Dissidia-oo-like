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
    Confirm = 2, // 1は廃止したカーソル移動。保存済みの値がずれないように空けておく
    Cancel,
    LionRoar,
    DamageToEnemy,
    DamageToAlly,
    Heal,
    AbilityListShown,
    AbilityEnhanced,
}
