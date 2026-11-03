using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// AbilityDataAsset.Power のインスペクター上のツールチップの検証(チケット#366「ダメージ・回復量の計算式の変更」の仕様節「Powerの意味」)。
// 仕様: Power = 「技の持ち主が素のAttackで、Defense 100の相手に1発当てたときのダメージ」(回復技は1発の回復量)。
//       インスペクターのPower欄に、この意味のツールチップを付ける。
// 文言そのものは仕様に無いので、意味を構成する語(素のAttack・Defense 100・回復)が含まれることだけを確かめる
public class AbilityDataAsset_PowerTooltip_Test
{
    static TooltipAttribute PowerTooltip() =>
        typeof(AbilityDataAsset).GetField(nameof(AbilityDataAsset.Power), BindingFlags.Public | BindingFlags.Instance)
            .GetCustomAttribute<TooltipAttribute>();

    // Power欄に[Tooltip]属性が付いていて、文言が空でない
    [Test]
    public void Power_Tooltip属性が付いている()
    {
        var tooltip = PowerTooltip();

        Assert.IsNotNull(tooltip);
        Assert.IsFalse(string.IsNullOrWhiteSpace(tooltip.tooltip));
    }

    // ツールチップに、基準が「素のAttack」であることが書かれている
    [Test]
    public void Power_ツールチップに素のAttackが基準であることが書かれている()
    {
        StringAssert.Contains("素のAttack", PowerTooltip().tooltip);
    }

    // ツールチップに、基準の相手が「Defense 100」であることが書かれている
    [Test]
    public void Power_ツールチップにDefense100の相手が基準であることが書かれている()
    {
        StringAssert.Contains("Defense 100", PowerTooltip().tooltip);
    }

    // ツールチップに、回復技では回復量を表すことが書かれている
    [Test]
    public void Power_ツールチップに回復技では回復量であることが書かれている()
    {
        StringAssert.Contains("回復", PowerTooltip().tooltip);
    }
}
