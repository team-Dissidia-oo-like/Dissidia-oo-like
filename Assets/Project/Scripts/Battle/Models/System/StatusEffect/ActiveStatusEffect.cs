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

    public string Name => Asset.Name;
    public EffectFrame Frame => Asset.Frame;
}
