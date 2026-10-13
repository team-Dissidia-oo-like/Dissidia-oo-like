using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Addressable配下の実アセット「青龍の加護」「濡烏の加護」が同居しない(相互排他になっている)ことを検証する。
// アセットの読み込みのみで、書き換えは行わない。
public class SamuraiBlessingExclusivity_Test
{
    const string SeiryuPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/青龍の加護.asset";
    const string NurebaPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/濡烏の加護.asset";

    static BuffDataAsset Load(string path) => AssetDatabase.LoadAssetAtPath<BuffDataAsset>(path);

    // 2つの加護アセットがどちらもMutuallyExclusiveBuffDataAssetである(素のBuffDataAssetだと排他が働かない)
    [TestCase(SeiryuPath)]
    [TestCase(NurebaPath)]
    public void 加護アセットはMutuallyExclusiveBuffDataAssetである(string path)
    {
        Assert.IsInstanceOf<MutuallyExclusiveBuffDataAsset>(Load(path));
    }

    // 青龍の加護の競合相手に濡烏の加護が設定されている(片方向だけの設定を検出する)
    [Test]
    public void 青龍の加護の競合相手は濡烏の加護である()
    {
        var seiryu = Load(SeiryuPath) as MutuallyExclusiveBuffDataAsset;
        var nureba = Load(NurebaPath);

        Assert.AreSame(nureba, seiryu?.ConflictingBuff);
    }

    // 濡烏の加護の競合相手に青龍の加護が設定されている(片方向だけの設定を検出する)
    [Test]
    public void 濡烏の加護の競合相手は青龍の加護である()
    {
        var nureba = Load(NurebaPath) as MutuallyExclusiveBuffDataAsset;
        var seiryu = Load(SeiryuPath);

        Assert.AreSame(seiryu, nureba?.ConflictingBuff);
    }

    // StatusEffectManagerで片方の加護を付与した後にもう片方を付与すると、後から付与した方だけが残る(両方の順番で)
    [TestCase(SeiryuPath, NurebaPath)]
    [TestCase(NurebaPath, SeiryuPath)]
    public void 片方の加護の後にもう片方を付与すると後から付与した方だけが残る(string firstPath, string laterPath)
    {
        var created = new List<Object>();
        var (manager, characterId) = CreateManagerWithCharacter(created);
        var first = Load(firstPath);
        var later = Load(laterPath);
        manager.TryApply(characterId, first);

        manager.TryApply(characterId, later);

        CollectionAssert.AreEqual(
            new StatusEffectDataAsset[] { later },
            manager.GetActiveEffects(characterId).Select(e => e.Asset).ToList());

        DestroyAll(created);
    }

    // MutuallyExclusiveBuffDataAsset.OnAppliedは対象キャラを解決できないと何もしないため、BattleMemberManagerに実在するキャラを用意する
    static (StatusEffectManager, string characterId) CreateManagerWithCharacter(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Speed = 10f;
        player.HP = 100;
        EnsureId(player);
        created.Add(player);
        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Speed = 10f;
        enemy.HP = 100;
        EnsureId(enemy);
        created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new StatusEffectManager(turnManager, battleMemberManager);
        var characterId = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player).Id;

        return (manager, characterId);
    }

    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // CreateInstanceで作ったものだけを破棄する(読み込んだ実アセットは破棄しない)
    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }
}
