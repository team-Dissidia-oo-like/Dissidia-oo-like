// アビリティの行動負荷(AbilityDataAsset.ActionLoad)。使用後に次の手番がどれだけ早く来るかを決める
public enum ActionLoad
{
    Normal, // 通常。使用後のゲージは変わらない(既定)
    Light,  // 軽い。使用後に使用者のゲージを戻して、次の手番を早める
}
