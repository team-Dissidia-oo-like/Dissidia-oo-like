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

    // 付与中、持ち主の攻撃力に掛ける倍率(1=変化なし)。ダメージを計算する時点で読む。特殊パラメータの値で変わる効果(加速)のために、
    // 持ち主の特殊パラメータの値を引く関数を受け取る。複数の効果の倍率は掛け合わせる
    public virtual float GetAttackMultiplier(System.Func<SpecialParameterDataAsset, int> getSpecialParameterValue) => 1f;

    // 付与中、持ち主が与えるダメージに、技の何発目か(hitIndex。0始まり)に応じて掛ける倍率(1=変化なし)。回復量には掛けない(アドレナリン)
    public virtual float GetHitDamageMultiplier(int hitIndex) => 1f;

    // trueなら、持ち主の手番の終わりに、持ち主の次の行動順を1つ上げる(加速)。複数付いていても上げるのは1つだけ
    public virtual bool HastensOnOwnTurnEnd => false;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
