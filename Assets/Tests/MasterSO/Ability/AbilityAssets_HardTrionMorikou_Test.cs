using System.Linq;
using NUnit.Framework;
using UnityEditor;

// Hardのトライオン・モリコーの新しい技(暴れ狂う・咆哮・真空刃・粘性オイル)の実アセットが、ゲームデータどおりに設定されていることの検証。
// アセットの読み込みのみで、書き換えは行わない(AbilityAssets_Abareru_Testと同じ方針)。
// 根拠: Spec-Documents ゲームデータ/敵/Tamasai2026/Hard/トライオン/アビリティ/暴れ狂う.md・咆哮.md・バフ・デバフ/誇示.md、
//       ゲームデータ/敵/Tamasai2026/Hard/モリコー/アビリティ/真空刃.md・粘性オイル.md・バフ・デバフ/追い風.md・粘性オイル.md
// 設計書に無い前提: アセットのパスは各ページの「コード:」の記載どおり。効果の割合・下げ幅のフィールド名は
//                   StatRateBuffDataAsset_Test・ViscousOilDebuffDataAsset_Test・HpStopperStageActiveConditionDataAsset_Testの冒頭コメントを参照
public class AbilityAssets_HardTrionMorikou_Test
{
    const float Tolerance = 1e-4f;
    const string RampagePath = "Assets/Project/Addressable/BattleData/Abilities/Enemies/Lion/暴れ狂う.asset";
    const string RoarPath = "Assets/Project/Addressable/BattleData/Abilities/Enemies/Lion/咆哮.asset";
    const string VacuumBladePath = "Assets/Project/Addressable/BattleData/Abilities/Enemies/Bat/真空刃.asset";
    const string ViscousOilPath = "Assets/Project/Addressable/BattleData/Abilities/Enemies/Bat/粘性オイル.asset";

    static AbilityDataAsset Load(string path)
    {
        var ability = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(path);
        Assert.IsNotNull(ability, $"アセットが読み込めないとこのテストの意味がないため: {path}");
        return ability;
    }

    // 暴れ狂う: ランダムな相手・無属性・近接物理・威力15・7回攻撃
    [Test]
    public void 暴れ狂うは無属性近接物理の威力15でランダムな相手への7回攻撃()
    {
        var ability = Load(RampagePath);

        Assert.Multiple(() =>
        {
            Assert.AreEqual(AbilityTarget.RandomOpponent, ability.Target);
            Assert.AreEqual(AttributeType.None, ability.Attribute);
            Assert.AreEqual(AttackType.Melee, ability.AttackType);
            Assert.AreEqual(15f, ability.Power, Tolerance);
            Assert.AreEqual(7, ability.AttackCount);
        });
    }

    // 暴れ狂う: モーションはあばれると同じ(Abareru)で、発動条件は無い
    [Test]
    public void 暴れ狂うはあばれるのモーションで発動条件が無い()
    {
        var ability = Load(RampagePath);

        Assert.AreEqual("Abareru", ability.MotionStateName);
        Assert.IsTrue(ability.ActivationConditions == null || ability.ActivationConditions.Length == 0);
    }

    // 咆哮: 全体・無属性・遠距離物理・威力40・1回攻撃
    [Test]
    public void 咆哮は無属性遠距離物理の威力40で全体への1回攻撃()
    {
        var ability = Load(RoarPath);

        Assert.Multiple(() =>
        {
            Assert.AreEqual(AbilityTarget.All, ability.Target);
            Assert.AreEqual(AttributeType.None, ability.Attribute);
            Assert.AreEqual(AttackType.Ranged, ability.AttackType);
            Assert.AreEqual(40f, ability.Power, Tolerance);
            Assert.AreEqual(1, ability.AttackCount);
        });
    }

    // 咆哮: 使った後、自分を含む生きている味方全員に誇示を付ける
    [Test]
    public void 咆哮は自分を含む味方全員に誇示を付ける()
    {
        var ability = Load(RoarPath);

        Assert.AreEqual(BuffRecipient.AllAllies, ability.TriggeredBuffRecipient);
        Assert.AreEqual(1, ability.TriggeredBuffs.Length);
        Assert.AreEqual("誇示", ability.TriggeredBuffs[0].Name);
    }

    // 誇示: 攻撃力を素の値の10%、守備力を素の値の20%上げる(素早さは上げない)、銀枠3ターンのバフ
    [Test]
    public void 誇示は攻撃力10パーセント守備力20パーセントの銀枠3ターンのバフ()
    {
        var boast = Load(RoarPath).TriggeredBuffs[0] as StatRateBuffDataAsset;
        Assert.IsNotNull(boast, "誇示がStatRateBuffDataAssetではない");

        Assert.Multiple(() =>
        {
            Assert.AreEqual(0.1f, boast.AttackRate, Tolerance);
            Assert.AreEqual(0.2f, boast.DefenseRate, Tolerance);
            Assert.AreEqual(0f, boast.SpeedRate, Tolerance);
            Assert.AreEqual(EffectFrame.Silver, boast.Frame);
            Assert.AreEqual(3, boast.DurationTurns);
        });
    }

    // 咆哮: モーションはブレスを流用する(Breath)
    [Test]
    public void 咆哮はブレスのモーションを使う()
    {
        Assert.AreEqual("Breath", Load(RoarPath).MotionStateName);
    }

    // 真空刃: 全体・無属性・遠距離物理・威力30・1回攻撃で、行動負荷が軽い
    [Test]
    public void 真空刃は無属性遠距離物理の威力30で全体への1回攻撃で行動負荷が軽い()
    {
        var ability = Load(VacuumBladePath);

        Assert.Multiple(() =>
        {
            Assert.AreEqual(AbilityTarget.All, ability.Target);
            Assert.AreEqual(AttributeType.None, ability.Attribute);
            Assert.AreEqual(AttackType.Ranged, ability.AttackType);
            Assert.AreEqual(30f, ability.Power, Tolerance);
            Assert.AreEqual(1, ability.AttackCount);
            Assert.AreEqual(ActionLoad.Light, ability.ActionLoad);
        });
    }

    // 真空刃: 使った後、自分を含む生きている味方全員に追い風を付ける
    [Test]
    public void 真空刃は自分を含む味方全員に追い風を付ける()
    {
        var ability = Load(VacuumBladePath);

        Assert.AreEqual(BuffRecipient.AllAllies, ability.TriggeredBuffRecipient);
        Assert.AreEqual(1, ability.TriggeredBuffs.Length);
        Assert.AreEqual("追い風", ability.TriggeredBuffs[0].Name);
    }

    // 追い風: 素早さを素の値の10%上げる(攻撃力・守備力は上げない)、銀枠2ターンのバフ
    [Test]
    public void 追い風は素早さ10パーセントの銀枠2ターンのバフ()
    {
        var tailwind = Load(VacuumBladePath).TriggeredBuffs[0] as StatRateBuffDataAsset;
        Assert.IsNotNull(tailwind, "追い風がStatRateBuffDataAssetではない");

        Assert.Multiple(() =>
        {
            Assert.AreEqual(0f, tailwind.AttackRate, Tolerance);
            Assert.AreEqual(0f, tailwind.DefenseRate, Tolerance);
            Assert.AreEqual(0.1f, tailwind.SpeedRate, Tolerance);
            Assert.AreEqual(EffectFrame.Silver, tailwind.Frame);
            Assert.AreEqual(2, tailwind.DurationTurns);
        });
    }

    // 真空刃: モーションは超音波を流用する(Chouonpa)
    [Test]
    public void 真空刃は超音波のモーションを使う()
    {
        Assert.AreEqual("Chouonpa", Load(VacuumBladePath).MotionStateName);
    }

    // 粘性オイル(技): 全体・無属性・遠距離物理・威力30・1回攻撃
    [Test]
    public void 粘性オイルは無属性遠距離物理の威力30で全体への1回攻撃()
    {
        var ability = Load(ViscousOilPath);

        Assert.Multiple(() =>
        {
            Assert.AreEqual(AbilityTarget.All, ability.Target);
            Assert.AreEqual(AttributeType.None, ability.Attribute);
            Assert.AreEqual(AttackType.Ranged, ability.AttackType);
            Assert.AreEqual(30f, ability.Power, Tolerance);
            Assert.AreEqual(1, ability.AttackCount);
        });
    }

    // 粘性オイル(技): 発動条件は「自分のHPストッパーの1段目(番号0)が止まっている」の1つだけ
    [Test]
    public void 粘性オイルの発動条件はHPストッパーの1段目が止まっていること()
    {
        var ability = Load(ViscousOilPath);

        Assert.AreEqual(1, ability.ActivationConditions.Length);
        var condition = ability.ActivationConditions[0] as HpStopperStageActiveConditionDataAsset;
        Assert.IsNotNull(condition, "発動条件がHpStopperStageActiveConditionDataAssetではない");
        Assert.AreEqual(0, condition.StageIndex);
    }

    // 粘性オイル(技): 発動条件が成立している間は確率100%で使う
    [Test]
    public void 粘性オイルは発動条件の成立中に確率100パーセントで使う()
    {
        Assert.AreEqual(1f, Load(ViscousOilPath).ActivationProbability, Tolerance);
    }

    // 粘性オイル(技): 相手全員に粘性オイル(デバフ)を付ける
    [Test]
    public void 粘性オイルは粘性オイルのデバフを付ける()
    {
        var ability = Load(ViscousOilPath);

        Assert.AreEqual(1, ability.TriggeredDebuffs.Length);
        Assert.IsInstanceOf<ViscousOilDebuffDataAsset>(ability.TriggeredDebuffs[0]);
    }

    // 粘性オイル(デバフ): 火耐性−0.5・守備力−20・素早さ−素の値の10%、銀枠3ターン
    [Test]
    public void 粘性オイルのデバフは火耐性0点5守備力20素早さ10パーセント下げる銀枠3ターン()
    {
        var oil = Load(ViscousOilPath).TriggeredDebuffs.OfType<ViscousOilDebuffDataAsset>().First();

        Assert.Multiple(() =>
        {
            Assert.AreEqual(0.5f, oil.FireResistanceAmount, Tolerance);
            Assert.AreEqual(20f, oil.DefenseAmount, Tolerance);
            Assert.AreEqual(0.1f, oil.SpeedRate, Tolerance);
            Assert.AreEqual(EffectFrame.Silver, oil.Frame);
            Assert.AreEqual(3, oil.DurationTurns);
        });
    }

    // 粘性オイル(技): モーションはオイルと同じ(Oil)
    [Test]
    public void 粘性オイルはオイルのモーションを使う()
    {
        Assert.AreEqual("Oil", Load(ViscousOilPath).MotionStateName);
    }
}
