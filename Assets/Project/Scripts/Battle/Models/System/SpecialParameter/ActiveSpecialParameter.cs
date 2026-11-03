using R3;

public class ActiveSpecialParameter
{
    public ActiveSpecialParameter(SpecialParameterDataAsset asset)
    {
        Asset = asset;
        _value = new ReactiveProperty<int>(asset.InitialValue);
    }

    // 値の変化をViewへ流すため、ReactivePropertyで持つ(同じ値を入れても流れない)
    readonly ReactiveProperty<int> _value;

    public SpecialParameterDataAsset Asset { get; }
    public int Value
    {
        get => _value.Value;
        set => _value.Value = value;
    }

    // 購読した瞬間に今の値を流し、その後は値が変わるたびに流す
    public ReadOnlyReactiveProperty<int> ObservableValue => _value;
}
