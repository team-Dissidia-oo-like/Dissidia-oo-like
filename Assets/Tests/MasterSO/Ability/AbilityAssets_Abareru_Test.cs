using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセット「あばれる」(トライオン)が、ランダムな対象への4回攻撃として設定されていることの検証。アセットの読み込みのみで、書き換えは行わない。
// 根拠: チケット#322の実装方針「アセット」、Spec-Documents システム/アビリティ実行.md「敵のアビリティ」(あばれる = 4回攻撃)・
//       「ランダムな相手への複数回攻撃」、設計判断/アビリティ実行.md D-201
public class AbilityAssets_Abareru_Test
{
    const string AbareruPath = "Assets/Project/Addressable/BattleData/Abilities/Enemies/Lion/あばれる.asset";

    // あばれるの対象は、1発ごとに相手を選び直すRandomOpponentである
    [Test]
    public void あばれるの対象はRandomOpponentである()
    {
        var ability = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(AbareruPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.AreEqual(AbilityTarget.RandomOpponent, ability.Target);
    }

    // あばれるの攻撃回数は4のまま変わらない
    [Test]
    public void あばれるの攻撃回数は4である()
    {
        var ability = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(AbareruPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.AreEqual(4, ability.AttackCount);
    }
}
