public class ActiveStatusEffect
{
    public ActiveStatusEffect(StatusEffectDataAsset asset, int appliedOrder)
    {
        Asset = asset;
        RemainingTurns = asset.DurationTurns;
        AppliedOrder = appliedOrder;
    }

    public StatusEffectDataAsset Asset { get; }
    public int RemainingTurns { get; set; }
    public int AppliedOrder { get; }

    public string Name => Asset.Name;
    public EffectFrame Frame => Asset.Frame;
}
