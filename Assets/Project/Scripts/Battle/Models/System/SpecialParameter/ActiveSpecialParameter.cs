public class ActiveSpecialParameter
{
    public ActiveSpecialParameter(SpecialParameterDataAsset asset)
    {
        Asset = asset;
        Value = asset.InitialValue;
    }

    public SpecialParameterDataAsset Asset { get; }
    public int Value { get; set; }
}
