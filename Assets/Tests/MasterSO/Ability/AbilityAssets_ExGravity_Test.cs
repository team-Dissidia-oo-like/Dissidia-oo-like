using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセット「EX-グラビティ」(ボルテージャー)が、固定ダメージの技として設定されていることの検証。アセットの読み込みのみで、書き換えは行わない。
// 根拠: Notionチケット#424「グラビティを固定ダメージにする 実装」の実装方針
//   (AbilityDataAsset に IsFixedDamage(既定 false)を追加し、EX-グラビティ.asset で true にする)
public class AbilityAssets_ExGravity_Test
{
    const string ExGravityPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Voltager/EX-グラビティ.asset";

    // EX-グラビティは固定ダメージの技である(IsFixedDamage = true)
    [Test]
    public void EXグラビティは固定ダメージの技である()
    {
        var ability = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(ExGravityPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.IsTrue(ability.IsFixedDamage);
    }
}
