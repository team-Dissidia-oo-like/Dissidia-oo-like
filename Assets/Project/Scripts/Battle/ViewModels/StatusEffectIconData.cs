using UnityEngine;

// 状態効果アイコン1個ぶんの表示用の値。ViewにModelの型(ActiveStatusEffect等)を触らせないため、
// StatusEffectDisplay_ViewModelが通知のたびにActiveStatusEffectから値を写して作り直す(可変なModelを握らせない)。
public readonly struct StatusEffectIconData
{
    public StatusEffectIconData(Sprite icon, string placeholderLetter, bool isBuff, EffectFrame frame, int remainingTurns, int key)
    {
        Icon = icon;
        PlaceholderLetter = placeholderLetter;
        IsBuff = isBuff;
        Frame = frame;
        RemainingTurns = remainingTurns;
        Key = key;
    }

    public Sprite Icon { get; }               // アイコン画像。nullならView側で仮表示にする
    public string PlaceholderLetter { get; }  // 仮表示用の文字(効果名の1文字目。効果名が空なら空文字)。画像の有無にかかわらず持つ
    public bool IsBuff { get; }               // バフならtrue、デバフならfalse(仮表示の地の色の出し分けに使う)
    public EffectFrame Frame { get; }         // 格(縁取りの出し分けに使う)
    public int RemainingTurns { get; }        // 残りターン
    public int Key { get; }                   // 付与1回ごとに一意な識別子(付与順の通し番号)。同名の付け直し・奪取/移動では新しい値になる。Viewが付与・解除を見分けてフェードするのに使う
}
