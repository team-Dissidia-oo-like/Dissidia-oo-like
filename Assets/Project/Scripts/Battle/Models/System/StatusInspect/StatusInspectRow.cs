// バフ・デバフ確認画面の行1件(カーソルが止まる単位)。キャラの行か、開いたキャラの下に並ぶ特殊パラメータ・効果の行のどれか。
// 説明文は行にせず、特殊パラメータ・効果の行のIsExpandedで表す(説明文にはカーソルを止めない)。
public readonly struct StatusInspectRow
{
    public StatusInspectRow(CharacterStatus character, ActiveStatusEffect effect, bool isExpanded)
        : this(character, effect, null, isExpanded)
    {
    }

    StatusInspectRow(CharacterStatus character, ActiveStatusEffect effect, SpecialParameterDataAsset specialParameter, bool isExpanded)
    {
        Character = character;
        Effect = effect;
        SpecialParameter = specialParameter;
        IsExpanded = isExpanded;
    }

    // 特殊パラメータ(ボルテージ)の行。キャラの行を作るときの new(character, null, ...) と区別するため、コンストラクタを分けずにここで作る
    public static StatusInspectRow ForSpecialParameter(CharacterStatus character, SpecialParameterDataAsset specialParameter, bool isExpanded) =>
        new(character, null, specialParameter, isExpanded);

    public CharacterStatus Character { get; } // 行の持ち主。効果の行でも、その効果が付いているキャラを持つ
    public ActiveStatusEffect Effect { get; } // 効果の行のときだけ。それ以外の行ではnull
    public SpecialParameterDataAsset SpecialParameter { get; } // 特殊パラメータ(ボルテージ)の行のときだけ。それ以外の行ではnull
    public bool IsExpanded { get; } // キャラの行: 効果一覧が開いているか / 特殊パラメータ・効果の行: 説明文が開いているか

    public bool IsCharacter => Effect == null && SpecialParameter == null;
    public bool IsSpecialParameter => SpecialParameter != null;
}
