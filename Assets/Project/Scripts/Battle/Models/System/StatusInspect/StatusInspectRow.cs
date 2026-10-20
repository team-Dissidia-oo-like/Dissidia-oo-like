// バフ・デバフ確認画面の行1件(カーソルが止まる単位)。キャラの行か、開いたキャラの下に並ぶ効果の行のどちらか。
// 説明文は行にせず、効果の行のIsExpandedで表す(説明文にはカーソルを止めない)。
public readonly struct StatusInspectRow
{
    public StatusInspectRow(CharacterStatus character, ActiveStatusEffect effect, bool isExpanded)
    {
        Character = character;
        Effect = effect;
        IsExpanded = isExpanded;
    }

    public CharacterStatus Character { get; } // 行の持ち主。効果の行でも、その効果が付いているキャラを持つ
    public ActiveStatusEffect Effect { get; } // 効果の行のときだけ。キャラの行ではnull
    public bool IsExpanded { get; } // キャラの行: 効果一覧が開いているか / 効果の行: 説明文が開いているか

    public bool IsCharacter => Effect == null;
}
