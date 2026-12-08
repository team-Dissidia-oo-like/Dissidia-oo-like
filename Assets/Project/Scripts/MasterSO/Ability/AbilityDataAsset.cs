using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "AbilityData", menuName = "Scriptable Objects/AbilityDataAsset")]
public class AbilityDataAsset : ScriptableObject
{
    [SerializeField, ReadOnly] string id;
    public string Id => id;
    public string Name;
    // アビリティ選択中にAキーを押している間、吹き出しに表示する詳細説明文
    [TextArea] public string Description;

    // 戦闘中に使える最大回数。0以下は無制限(EXのアビリティ・敵のアビリティ)。Notionのアビリティの「使用可能回数」と同じ値を入れる(D-207)
    [Min(0)] public int MaxUses;

    // EXのチャージの必要量。0はチャージ無し(いつでも使える)。1以上なら、この量が溜まるまで使えない(D-260)。
    // すり替わるEX(憑依斬)は一覧に並ぶ元のアビリティにだけ入れ、すり替わり先は0のままにする(D-263)。MaxUsesと両方は設定しない(表示が重なる)
    [Min(0)] public int ChargeRequired;

    // 持ち主が素のAttackで、Defense 100の相手に1発当てたときのダメージ(回復技なら1発の回復量)。
    // 実際の値はAttackの増減・相手のDefense・耐性などで変わる(AbilityExecutor.CalculateDamagePerHit)
    [Tooltip("持ち主が素のAttackで、Defense 100の相手に1発当てたときのダメージ(回復技は回復量)")]
    public float Power;
    // 固定ダメージの技か(例: EX-グラビティ)。trueなら、対象の防御・属性耐性・攻撃タイプ耐性と被ダメージを減らす効果(気合も使わない)を無視し、
    // クリティカルにならず、弱点の印も付かない。使用者のAttackの増減・与ダメージの倍率と、対象の被ダメージを増やす効果は掛かる
    [Tooltip("固定ダメージの技か。対象の防御・耐性・軽減を無視し、クリティカルにならない")]
    public bool IsFixedDamage;
    public int AttackCount;
    public AttackType AttackType;
    public AttributeType Attribute;
    public AbilityTarget Target;
    // 使用後に次の手番がどれだけ早く来るか。Lightなら使用者のゲージを戻して早める(TurnOrderCalculator.GaugeRefund)。既定は通常
    public ActionLoad ActionLoad;
    // ヒットでダメージを与えるか、HPを回復するか。既定はダメージ。Healのとき回復量は Power × 使用者のAttack / 使用者の素のAttack
    // (対象の防御・耐性は見ない。最大HPで頭打ちになる)
    public AbilityEffectType EffectType;

    public BuffDataAsset[] TriggeredBuffs;
    // TriggeredBuffsを誰に付けるか(D-191)。既定は使った本人。付けたキャラ(Source)はどの付き先でも使った本人
    public BuffRecipient TriggeredBuffRecipient;
    public DebuffDataAsset[] TriggeredDebuffs;

    // 発動時に再生するAnimatorのstate名(Animator.Playで直接指定する)。キャラクターごとに同名のstateを用意する運用とする
    public string MotionStateName;

    // 使うのに必要なバフ。使用者がすべてまとっているときだけ使える。空(またはnull)なら常に使える
    public BuffDataAsset[] RequiredBuffs;

    // 敵AIがこのアビリティを使いやすくなる発動条件。すべて成立している間はActivationProbabilityの確率で選ばれ、成立していなければ選ばれない(D-153・D-154)。
    // 空(またはnull)なら条件なし。使用可否(RequiredBuffs)とは別物で、プレイヤーのメニューには影響しない
    public AbilityActivationConditionDataAsset[] ActivationConditions;

    // 発動条件がすべて成立しているとき、敵AIがこのアビリティを選ぶ確率(0〜1)。外れたら条件なしのアビリティから選ぶ。
    // 成立したアビリティの確率の合計が1を超えたら比率を保って1に縮める。ActivationConditionsが空なら使わない
    [Range(0f, 1f)] public float ActivationProbability = 0.5f;

    // 使用者の状態から、このアビリティを今使えるかを判定する。既定はRequiredBuffsをすべてまとっているか、かつ回数が残っているか、かつチャージが溜まっているか。
    // バフ以外の条件が必要な派生はこれを上書きする(チャージの判定はIsChargedで残すこと)
    public virtual bool IsUsable(IAbilityContext context)
    {
        if (!IsCharged(context)) return false;
        foreach (var buff in RequiredBuffs ?? System.Array.Empty<BuffDataAsset>())
        {
            if (buff == null)
            {
                Debug.LogWarning($"{nameof(AbilityDataAsset)}({name}): RequiredBuffsにnullの要素があります。この要素は無視します。");
                continue;
            }
            if (!context.Self.HasBuff(buff.Id)) return false;
        }
        // 回数制限があり、残りが0なら使えない。残りを数えていない(null)なら制限しない
        if (MaxUses > 0 && context.GetSelfRemainingUses(this) <= 0) return false;
        return true;
    }

    // チャージが溜まっているか。チャージ無し、または残量を数えていない(null)なら制限しない
    protected bool IsCharged(IAbilityContext context)
    {
        if (ChargeRequired <= 0) return true;
        var charge = context.GetSelfCharge(this);
        return charge == null || charge.Value >= ChargeRequired;
    }

    public virtual int CalculateAttackCount(IAbilityContext context) => AttackCount;

    // 発動時に再生するAnimatorのstate名を使用者の状態から決める。既定は固定のMotionStateName。
    // 攻撃回数を変える派生は、その攻撃回数ぶんのOnHitを置いたstateを返すこと(OnHitの数とヒット数を一致させるため)
    public virtual string ResolveMotionStateName(IAbilityContext context) => MotionStateName;
    public virtual float CalculatePower(IAbilityContext context) => Power;

    // 使用者の状態で内容が変化しているときの表示名(例: 疾風斬り+)。アビリティ選択のパネルを裏返して出す名前に使う。
    // 変化していなければnull。既定は変化の仕組みを持たないため常にnull
    public virtual string ResolveEnhancedName(IAbilityContext context) => null;

    // 使用者の状態で、実際に使うアビリティを決める(例: 加護に応じて憑依斬(濡鳥)/憑依斬(青龍)にすり替わる)。
    // 既定はすり替わらず自分自身
    public virtual AbilityDataAsset ResolveVariant(IAbilityContext context) => this;

    // 使用者の状態で、撃ち終わった後にもう一度発動するか(追撃。D-256)を決める。既定は追撃しない。
    // AbilityExecutor.Executeがすり替わり先について、TriggeredBuffsの付与より前に1回だけ読む(D-257)
    public virtual bool HasFollowUp(IAbilityContext context) => false;

    // ダメージ計算に収まらない追加効果(バフ奪取・デバフ付与・行動順操作など)を発動する。デフォルトは何もしない。
    // アビリティ1回につき1回だけ、対象全員のIDを渡して呼ぶ(D-169)。呼ばれるのはモーションの決まった瞬間で、
    // 使った直後ではない(D-168)。その間にヒットで倒れた対象がいるので、生きているかは派生側がcharactersで確かめる
    public virtual void ApplyAdditionalEffect(
        string userId,
        IReadOnlyList<string> targetIds,
        StatusEffectManager statusEffectManager,
        TurnOrderCalculator turnOrderCalculator,
        IReadOnlyList<CharacterStatus> characters,
        IRandomSource random)
    {
    }

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            id = System.Guid.NewGuid().ToString();
        }
    }
}
