using System.Linq;
using NUnit.Framework;
using UnityEditor;

// Addressable配下の全プレイヤーキャラ(PlayerDataAsset)の最大HPが、HPストッパー解除時の全回復量(HpStopperManager.FullHealAmount)以下で
// あることの検証。999を超えるキャラを追加すると、解除時の回復(一律FullHealAmount)で全回復にならなくなるため。
// 根拠: チケット#400 実装方針「仕様」(全プレイヤーキャラの最大HPはFullHealAmount以下である必要がある。ユーザー要望)
// アセットの読み込みのみで、書き換えは行わない。
public class PlayerDataAssets_MaxHp_Test
{
    const string PlayerDataFolder = "Assets/Project/Addressable/CharacterData/Player";

    static PlayerDataAsset[] LoadPlayerDataAssets() =>
        AssetDatabase.FindAssets("t:PlayerDataAsset", new[] { PlayerDataFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .Select(path => AssetDatabase.LoadAssetAtPath<PlayerDataAsset>(path))
            .Where(asset => asset != null)
            .ToArray();

    // 検査対象のPlayerDataAssetが1件以上見つかる(0件だと下の検査が素通りしてしまうため)
    [Test]
    public void PlayerDataAssetが1件以上見つかる()
    {
        Assert.IsNotEmpty(LoadPlayerDataAssets());
    }

    // 全PlayerDataAssetの最大HP(HP)がFullHealAmount以下である
    [Test]
    public void 全PlayerDataAssetの最大HPがFullHealAmount以下()
    {
        var assets = LoadPlayerDataAssets();
        Assert.IsNotEmpty(assets, "PlayerDataAssetが見つからないとこのテストの意味がないため");

        var overLimit = assets
            .Where(asset => asset.HP > HpStopperManager.FullHealAmount)
            .Select(asset => $"{AssetDatabase.GetAssetPath(asset)} ({asset.Name}: HP {asset.HP})")
            .ToList();

        CollectionAssert.IsEmpty(overLimit, $"最大HPがFullHealAmount({HpStopperManager.FullHealAmount})を超えるプレイヤーキャラがある");
    }
}
