using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセット「三日月の兜」が、追加ターンの目印の型(ExtraTurnOnWeaknessBuffDataAsset)に差し替わっていることの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) 設計判断/状態効果/個別効果.md D-226の補足(既存の三日月の兜のアセットは素の BuffDataAsset なので、
//       このクラスへ差し替える。持続ターンなど他の値は変えない)、システム/状態効果/個別効果.md(三日月の兜は持続2ターン)
// アセットの読み込みのみで、書き換えは行わない。素の BuffDataAsset のままだと、弱点を突いても追加ターンにならない
public class ExtraTurnOnWeaknessBuffAsset_Test
{
    const string HelmPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/三日月の兜.asset";

    // 実アセットの三日月の兜が ExtraTurnOnWeaknessBuffDataAsset である(素の BuffDataAsset だと判定されない)
    [Test]
    public void 三日月の兜のアセットはExtraTurnOnWeaknessBuffDataAssetである()
    {
        var helm = AssetDatabase.LoadAssetAtPath<BuffDataAsset>(HelmPath);

        Assert.IsNotNull(helm, "前提: アセットが読み込める");
        Assert.IsInstanceOf<ExtraTurnOnWeaknessBuffDataAsset>(helm);
    }

    // 差し替えても持続ターンは2のまま(他の値は変えない)
    [Test]
    public void 三日月の兜のアセットの持続ターンは2のまま()
    {
        var helm = AssetDatabase.LoadAssetAtPath<BuffDataAsset>(HelmPath);

        Assert.AreEqual(2, helm.DurationTurns);
    }

    // 差し替えても名前は「三日月の兜」のまま
    [Test]
    public void 三日月の兜のアセットの名前は変わらない()
    {
        var helm = AssetDatabase.LoadAssetAtPath<BuffDataAsset>(HelmPath);

        Assert.AreEqual("三日月の兜", helm.Name);
    }
}
