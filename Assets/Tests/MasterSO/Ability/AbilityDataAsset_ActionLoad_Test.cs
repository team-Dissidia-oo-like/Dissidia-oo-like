using NUnit.Framework;
using UnityEngine;

// AbilityDataAsset.ActionLoad(行動負荷の区分)の既定値の検証(ticket-327)。
// 根拠: チケット実装方針(Normalが既定値=0。既存アセットは未設定=Normalのまま)・Spec-Documents 設計判断/ターン進行.md D-203
public class AbilityDataAsset_ActionLoad_Test
{
    // 新しく作ったアビリティの行動負荷はNormal(既存のアセットは入れ直さなくても今までどおり戻し量0)
    [Test]
    public void ActionLoad_既定はNormal()
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        try
        {
            Assert.AreEqual(ActionLoad.Normal, ability.ActionLoad);
        }
        finally
        {
            Object.DestroyImmediate(ability);
        }
    }

    // ActionLoadのenumはNormalが0(シリアライズ済みの既存アセットで未設定だった値がNormalになる)
    [Test]
    public void ActionLoad_Normalの値は0()
    {
        Assert.AreEqual(0, (int)ActionLoad.Normal);
    }
}
