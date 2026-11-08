public class ActiveStatusEffect
{
    public ActiveStatusEffect(StatusEffectDataAsset asset, int appliedOrder, CharacterStatus source = null)
    {
        Asset = asset;
        RemainingTurns = asset.DurationTurns;
        AppliedOrder = appliedOrder;
        Source = source;
    }

    public StatusEffectDataAsset Asset { get; }
    public int RemainingTurns { get; set; }
    public int AppliedOrder { get; }
    // 効果を付与したキャラ(D-160)。付与元を渡さない経路で付いた効果はnull。奪取・移動では元の付与したキャラを引き継ぐ
    public CharacterStatus Source { get; }
    // 手番中の本人に付いた効果なら真。その手番の終わりでは持続ターンを減らさず、この印を外すだけにする(D-264)
    public bool SkipsNextTurnEndDecrement { get; set; }

    public string Name => Asset.Name;
    public EffectFrame Frame => Asset.Frame;
}
