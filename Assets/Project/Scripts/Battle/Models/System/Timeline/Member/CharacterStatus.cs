using System;
using System.Collections.Generic;
using System.Linq;
using R3;
using UnityEngine;

public class CharacterStatus
{
    public CharacterStatus(string id, string name, Sprite icon, CharacterTeam team, float speed, float attack, float defense, int maxHp)
    {
        Id = id;
        Name = name;
        Icon = icon;
        Team = team;
        Speed = speed;
        BaseSpeed = speed;
        Attack = attack;
        BaseAttack = attack;
        Defense = defense;
        BaseDefense = defense;
        MaxHp = maxHp;
        _currentHp = new ReactiveProperty<int>(maxHp);
    }

    // 敵AIの予測用の写し(CreatePreviewCopy)を作る。ダメージの式が読む値だけを写し、耐性の一覧は別のリストにする
    CharacterStatus(CharacterStatus source)
    {
        Id = source.Id;
        Name = source.Name;
        Icon = source.Icon;
        Team = source.Team;
        Speed = source.Speed;
        BaseSpeed = source.BaseSpeed;
        Attack = source.Attack;
        BaseAttack = source.BaseAttack;
        Defense = source.Defense;
        BaseDefense = source.BaseDefense;
        MaxHp = source.MaxHp;
        _currentHp = new ReactiveProperty<int>(source.CurrentHp.CurrentValue);
        AttributeResistance = new List<AttributeTypeResistanceEntry>(source.AttributeResistance);
        AttackTypeResistance = new List<AttackTypeResistanceEntry>(source.AttackTypeResistance);
    }

    // 技が付けるデバフを付けた後の状態を、本物を変えずに求めるための写し(D-269)。同じIdを持つ。
    // ダメージの式(AbilityExecutor.CalculateDamagePerHit)が読む値を増やしたら、ここにも写すこと
    public CharacterStatus CreatePreviewCopy() => new(this);

    public string Id { get; }
    public string Name { get; }
    public Sprite Icon { get; }
    public CharacterTeam Team { get; }

    // キャラクターデータから引き継いだ、戦闘フィールドに生成する3Dモデルのプレハブ。
    // 未設定(null)ならFieldCharacter_ParentViewが陣営ごとの既定プレハブで生成する
    public GameObject ModelPrefab { get; set; }

    // Edit画面での配置スロット(0始まり)。ターン順ノードのアイコン出し分けなど、陣営内での並び順を要する表示に使う
    public int PartyIndex { get; set; }
    public float NextTurnCount { get; set; }
    public float Speed { get; set; }
    public float Attack { get; set; }
    // キャラクターデータから引き継いだ素のAttack。バフ・デバフで変わらない。
    // アビリティのPowerは「持ち主が素のAttackで撃ったときの値」なので、ダメージ・回復量の式がAttackの増減の割合を求めるのに使う
    public float BaseAttack { get; }
    public float Defense { get; set; }
    // キャラクターデータから引き継いだ素のDefense・Speed。バフ・デバフで変わらない。
    // 割合で能力値を増減する効果(StatRateBuffDataAssetなど)とHPストッパーの防御力倍率が、増減量の基準に使う(D-285)
    public float BaseDefense { get; }
    public float BaseSpeed { get; }
    public int MaxHp { get; }

    readonly ReactiveProperty<int> _currentHp;

    // View側がHPバー表示のために購読する読み取り専用プロパティ
    public ReadOnlyReactiveProperty<int> CurrentHp => _currentHp;
    public bool IsAlive => _currentHp.CurrentValue > 0;

    // ダメージ量(正の値)を受け取り、HP下限値を下回らないようクランプしてHPへ反映する。
    // 下限値はHPストッパー未設定・解除済みなら0、発動中ならStopHp
    public void ApplyDamage(int amount)
    {
        // 既にHPが下限値より低い場合にダメージで回復してしまわないよう、現在HPも下限の候補に含める
        var lowerBound = Math.Min(HpStopper?.GetHpFloor() ?? 0, _currentHp.CurrentValue);
        _currentHp.Value = Math.Max(lowerBound, _currentHp.CurrentValue - amount);

        // 反映後のHPが初めてStopHpに達した(=ストッパーが発動した)場合はHpStopper側へ通知する。
        // HpStopperManagerがターン終了時にこれを拾い、解除メッセージと同じ仕組みで発動メッセージを表示する
        // 発動した瞬間に、その段の「止まっている間の防御力倍率」を掛ける(D-284)。戻すのは解除の確定時(ReleaseHpStopperDefense)
        if (HpStopper != null && _currentHp.CurrentValue <= HpStopper.StopHp)
        {
            if (HpStopper.TryActivate()) Defense += HpStopper.GetDefenseBonus(BaseDefense);
        }
    }

    // 解除が確定した段の防御力倍率の分を戻す。HpStopperManagerが段を次へ差し替える前に呼ぶ。
    // 素の防御力から足した量を求め直すので、止まっている間に付いた守備力ダウンなどの増減はそのまま残る
    public void ReleaseHpStopperDefense(HpStopper stopper)
    {
        if (stopper == null || !stopper.HasActivated) return;
        Defense -= stopper.GetDefenseBonus(BaseDefense);
    }

    // 回復量(正の値)を受け取り、最大HPを超えないようクランプしてHPへ反映する。
    // 0以下の量・戦闘不能(HP0以下)の対象には何もしない(蘇生はしない)。
    // HPストッパーには触れない(下限は減る側にしか使わず、TryActivateも呼ばない)
    public void ApplyHeal(int amount)
    {
        if (amount <= 0 || !IsAlive) return;

        _currentHp.Value = Math.Min(MaxHp, _currentHp.CurrentValue + amount);
    }

    // HPを直接値で設定する(テストでの初期状態セットアップ用)。0〜MaxHpにクランプする
    public void SetCurrentHp(int value)
    {
        _currentHp.Value = Math.Clamp(value, 0, MaxHp);
    }

    // 未設定(空リスト)なら耐性0%として扱う
    public List<AttributeTypeResistanceEntry> AttributeResistance { get; set; } = new();
    public List<AttackTypeResistanceEntry> AttackTypeResistance { get; set; } = new();

    // 未設定(空リスト)なら使用可能アビリティ無しとして扱う(敵は現状ここに何も入らない)
    public List<AbilityDataAsset> Abilities { get; set; } = new();

    // キャラクターデータから引き継いだ特殊パラメータの一覧。未設定(空リスト)なら何も持たない。
    // SpecialParameterTriggerSystemが戦闘開始時にこれを読んでSpecialParameterManagerへ登録する
    public List<SpecialParameterDataAsset> SpecialParameters { get; set; } = new();

    // 敵ギミック「HPストッパー」の現在アクティブな段のランタイム状態。未設定(null)ならストッパー無し。
    // BattleMemberManagerがEnemyDataAssetの設定から生成して代入する(現状プレイヤー側には代入されない)
    public HpStopper HpStopper { get; set; }

    // HpStopperの後に控える、まだアクティブになっていない残りの段(段階式ストッパー用)。
    // HpStopperManagerがHpStopperの解除確定のたびにここから1件取り出し、次のHpStopperへ差し替える
    public Queue<HpStopper> HpStopperQueue { get; set; } = new();

    public float GetAttributeResistance(AttributeType type) =>
        AttributeResistance.FirstOrDefault(e => e.Type == type).Value;

    // 属性の耐性にdeltaを足す(下げるなら負)。エントリが無ければ(耐性0扱い)deltaのエントリを追加する(D-195)。
    // 0.1のように2進数で割り切れない値は足して引いても元に戻らないことがある(戻らないと耐性0が極小の負になり弱点と判定される)ので、小数第4位で丸めて書く
    public void AddAttributeResistance(AttributeType type, float delta)
    {
        var index = AttributeResistance.FindIndex(e => e.Type == type);
        if (index < 0)
        {
            AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = type, Value = RoundResistance(delta) });
            return;
        }
        var entry = AttributeResistance[index];
        entry.Value = RoundResistance(entry.Value + delta);
        AttributeResistance[index] = entry;
    }

    static float RoundResistance(double value) => (float)Math.Round(value, 4);

    // 属性の弱点か(D-224)。耐性が0未満で、かつ無属性でないとき弱点。許容誤差は持たず、耐性を書き込む側が丸めて誤差を残さない。
    // ダメージ計算の弱点の印・三日月の兜・敵AIの発動条件は、耐性を直接比べず必ずこれを通す。無属性は耐性の値によらず弱点にならない
    public bool IsWeakTo(AttributeType type) =>
        type != AttributeType.None && GetAttributeResistance(type) < 0f;

    public float GetAttackTypeResistance(AttackType type) =>
        AttackTypeResistance.FirstOrDefault(e => e.Type == type).Value;
}
