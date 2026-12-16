using R3;

// キャラの特殊パラメータ(ボルテージ)の値を、頭上に出す文字列にして流す。
// 1キャラが持つ特殊パラメータは今は多くても1つ(ボルテージャーのボルテージ)なので、先頭の1つだけを出す
public class SpecialParameterDisplay_ViewModel
{
    public SpecialParameterDisplay_ViewModel(SpecialParameterManager specialParameterManager)
    {
        _specialParameterManager = specialParameterManager;
    }

    readonly SpecialParameterManager _specialParameterManager;

    // 特殊パラメータを持たないキャラではnull(表示しない)。持つキャラでは、購読した時点の値と、その後の変化を「V3」の形で流す
    public Observable<string> ObserveText(CharacterStatus character)
    {
        if (character.SpecialParameters == null || character.SpecialParameters.Count == 0) return null;

        var parameter = character.SpecialParameters[0];
        return _specialParameterManager.ObserveValue(character.Id, parameter).Select(value => $"V{value}");
    }
}
