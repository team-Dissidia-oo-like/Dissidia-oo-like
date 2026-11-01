using UnityEngine;

public abstract class StatusEffectDataAsset : ScriptableObject
{
    [SerializeField, ReadOnly] string id;
    public string Id => id;
    public string Name;
    public Sprite Icon; // 状態効果アイコンの画像。未設定(null)ならView側でバフ/デバフの色の地+効果名の1文字目の仮表示になる
    [TextArea] public string Description; // バフ・デバフ確認画面(Dキー押下中)で出す手書きの説明文。空なら確認画面では「説明なし」と出る

    public int DurationTurns;
    public EffectFrame Frame;

    // 効果が付与/解除された瞬間に発生するゲームプレイ上の副作用(ステータス増減、相互排他の解除など)。
    // デフォルトは何もしない。targetはStatusEffectManagerがcharacterIdから解決できなかった場合nullになりうる。
    public virtual void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
    }

    public virtual void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
    }

    // 付与中、持ち主が受けるダメージに掛ける倍率(1=軽減なし、0.7=30%軽減)。複数の効果の倍率は掛け合わせる(D-197)
    public virtual float DamageTakenMultiplier => 1f;

    // 付与中、持ち主が与えるダメージに掛ける倍率(1=変化なし、0.97=3%減)。複数の効果の倍率は掛け合わせる。回復量には掛けない(D-244)
    public virtual float DamageDealtMultiplier => 1f;

    // trueなら、DamageTakenMultiplierは持ち主が受ける最初の1ヒットにだけ掛かり、そのヒットのHP反映で解除される(D-196)
    public virtual bool IsConsumedByHit => false;

    // 持ち主に付いている間、incoming(これから付けようとする効果)の付与を断るか。断ると付与されない(D-199)
    public virtual bool PreventsApplicationOf(StatusEffectDataAsset incoming) => false;

    // 持ち主が攻撃を受けたときに撃つ反撃のアビリティ。既定はnull(反撃しない)。反撃の構えが上書きして返す(D-233)
    public virtual AbilityDataAsset CounterAbility => null;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
