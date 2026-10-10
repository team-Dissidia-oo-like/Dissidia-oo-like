using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Addressable配下に存在する既存DataAssetの.assetファイルに、Idが正しく付与・保存されていることを検証する。
// アセットの読み込みのみで、書き換えは行わない。
public class DataAssetIdInAddressable_Test
{
    const string AddressableRoot = "Assets/Project/Addressable";

    static readonly Type[] DataAssetBaseTypes =
    {
        typeof(AbilityDataAsset),
        typeof(CharacterDataAsset),
        typeof(MissionDataAsset),
        typeof(SpecialParameterDataAsset),
        typeof(StatusEffectDataAsset),
    };

    // .asset(YAML)ファイル内でトップレベルにシリアライズされたidの行
    static readonly Regex SerializedIdLine = new(@"^  id: *(.*?)\r?$", RegexOptions.Multiline);

    static List<(string path, ScriptableObject asset)> LoadAssets(Type baseType)
    {
        return AssetDatabase.FindAssets("t:ScriptableObject", new[] { AddressableRoot })
            .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
            .Distinct()
            .Select(path => (path, asset: AssetDatabase.LoadAssetAtPath<ScriptableObject>(path)))
            .Where(x => x.asset != null && baseType.IsInstanceOfType(x.asset))
            .ToList();
    }

    static string GetId(ScriptableObject asset) => asset switch
    {
        AbilityDataAsset a => a.Id,
        CharacterDataAsset c => c.Id,
        MissionDataAsset m => m.Id,
        SpecialParameterDataAsset s => s.Id,
        StatusEffectDataAsset e => e.Id,
        _ => throw new ArgumentException($"未対応の型: {asset.GetType().Name}"),
    };

    static string ReadSerializedId(string path)
    {
        var match = SerializedIdLine.Match(File.ReadAllText(path));
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    // 各DataAsset種別について、検証対象のアセットが1件以上見つかる(以降のテストが空振りしていないことの前提確認)
    [TestCaseSource(nameof(DataAssetBaseTypes))]
    public void Assets_AtLeastOneFound(Type baseType)
    {
        Assert.IsNotEmpty(LoadAssets(baseType));
    }

    // .assetファイル上にidがシリアライズされて保存されている(Editorでのロード時にOnValidateが採番した値ではなく、ディスクに永続化されている)
    [TestCaseSource(nameof(DataAssetBaseTypes))]
    public void AssetFiles_ContainSerializedNonEmptyId(Type baseType)
    {
        var missing = LoadAssets(baseType)
            .Where(x => string.IsNullOrEmpty(ReadSerializedId(x.path)))
            .Select(x => x.path)
            .ToList();

        Assert.IsEmpty(missing, "idが保存されていない:\n" + string.Join("\n", missing));
    }

    // ロードしたアセットのIdが、.assetファイルに保存されたidと一致する
    [TestCaseSource(nameof(DataAssetBaseTypes))]
    public void LoadedId_MatchesSerializedId(Type baseType)
    {
        var mismatched = LoadAssets(baseType)
            .Where(x => GetId(x.asset) != ReadSerializedId(x.path))
            .Select(x => $"{x.path}: loaded='{GetId(x.asset)}' file='{ReadSerializedId(x.path)}'")
            .ToList();

        Assert.IsEmpty(mismatched, "Idが一致しない:\n" + string.Join("\n", mismatched));
    }

    // 保存されているIdはすべてGuidとして解釈できる形式である
    [TestCaseSource(nameof(DataAssetBaseTypes))]
    public void AssetIds_AreValidGuid(Type baseType)
    {
        var invalid = LoadAssets(baseType)
            .Where(x => !Guid.TryParse(ReadSerializedId(x.path), out _))
            .Select(x => $"{x.path}: '{ReadSerializedId(x.path)}'")
            .ToList();

        Assert.IsEmpty(invalid, "Guid形式でない:\n" + string.Join("\n", invalid));
    }

    // 同じDataAsset種別の中でIdが重複していない(アセット複製時のId引き継ぎなどを検出する)
    [TestCaseSource(nameof(DataAssetBaseTypes))]
    public void AssetIds_AreUniqueWithinType(Type baseType)
    {
        var duplicated = LoadAssets(baseType)
            .GroupBy(x => GetId(x.asset))
            .Where(g => g.Count() > 1)
            .Select(g => $"'{g.Key}': {string.Join(", ", g.Select(x => x.path))}")
            .ToList();

        Assert.IsEmpty(duplicated, "Idが重複している:\n" + string.Join("\n", duplicated));
    }

    // DataAsset種別をまたいでもIdが重複していない
    [Test]
    public void AssetIds_AreUniqueAcrossAllTypes()
    {
        var duplicated = DataAssetBaseTypes
            .SelectMany(type => LoadAssets(type))
            .GroupBy(x => GetId(x.asset))
            .Where(g => g.Count() > 1)
            .Select(g => $"'{g.Key}': {string.Join(", ", g.Select(x => x.path))}")
            .ToList();

        Assert.IsEmpty(duplicated, "Idが重複している:\n" + string.Join("\n", duplicated));
    }
}
