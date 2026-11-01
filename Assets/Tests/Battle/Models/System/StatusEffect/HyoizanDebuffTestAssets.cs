using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// 憑依斬のデバフ(濡鳥の怨念・青龍の威圧)のテスト用アセットを作る。作ったものは Dispose で破棄する。
// 根拠: Spec-Documents システム/状態効果/憑依斬のデバフ.md(濡鳥の怨念: 与ダメ3%減・水耐性0.125下げ、青龍の威圧: 与ダメ3%減・被ダメ2%増・風耐性0.25下げ、銀枠・持続4ターン)、
//       設計判断/状態効果/個別効果.md D-246(MutuallyExclusiveDebuffDataAsset の派生 HyoizanDebuffDataAsset が、与ダメージの減少率・被ダメージの増加率・耐性を下げる属性と値を持つ)・D-247
// 設計書から決めきれず、こう仮定した点(HyoizanDebuffDataAsset のフィールド名と値の持ち方。名前が違えばこのファイルだけ直せばよい):
// - 与ダメージの減少率: public float DamageDealtDownRate(0.03 = 3%減 → DamageDealtMultiplier は 0.97)
// - 被ダメージの増加率: public float DamageTakenUpRate(0.02 = 2%増 → DamageTakenMultiplier は 1.02)
// - 耐性を下げる属性: public AttributeType ResistanceDownAttribute
// - 耐性を下げる値: public float ResistanceDownAmount(正の値で持ち、その分だけ下げる。0.125 → 耐性 -0.125)
// - 競合デバフは基底 MutuallyExclusiveDebuffDataAsset の ConflictingDebuff(既存)
public class HyoizanDebuffTestAssets : IDisposable
{
    public const float NurebaDealtDownRate = 0.03f;
    public const float NurebaResistanceDown = 0.125f;
    public const float SeiryuDealtDownRate = 0.03f;
    public const float SeiryuTakenUpRate = 0.02f;
    public const float SeiryuResistanceDown = 0.25f;

    readonly List<Object> _created = new();

    // 濡鳥の怨念: 与ダメ3%減・被ダメ変化なし・水耐性0.125下げ
    public HyoizanDebuffDataAsset CreateNureba(string name = "濡鳥の怨念", DebuffDataAsset conflicting = null) =>
        Create(name, NurebaDealtDownRate, 0f, AttributeType.Water, NurebaResistanceDown, conflicting);

    // 青龍の威圧: 与ダメ3%減・被ダメ2%増・風耐性0.25下げ
    public HyoizanDebuffDataAsset CreateSeiryu(string name = "青龍の威圧", DebuffDataAsset conflicting = null) =>
        Create(name, SeiryuDealtDownRate, SeiryuTakenUpRate, AttributeType.Wind, SeiryuResistanceDown, conflicting);

    // 互いを競合相手に設定した2つ(実アセットと同じく双方に設定する。D-113)
    public (HyoizanDebuffDataAsset Nureba, HyoizanDebuffDataAsset Seiryu) CreatePair()
    {
        var nureba = CreateNureba();
        var seiryu = CreateSeiryu(conflicting: nureba);
        nureba.ConflictingDebuff = seiryu;
        return (nureba, seiryu);
    }

    public HyoizanDebuffDataAsset Create(
        string name, float dealtDownRate, float takenUpRate, AttributeType attribute, float resistanceDown, DebuffDataAsset conflicting = null)
    {
        var asset = ScriptableObject.CreateInstance<HyoizanDebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 4;
        asset.Frame = EffectFrame.Silver;
        asset.DamageDealtDownRate = dealtDownRate;
        asset.DamageTakenUpRate = takenUpRate;
        asset.ResistanceDownAttribute = attribute;
        asset.ResistanceDownAmount = resistanceDown;
        asset.ConflictingDebuff = conflicting;
        _created.Add(asset);
        return asset;
    }

    public void Dispose()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }
}
