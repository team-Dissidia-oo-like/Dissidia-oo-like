using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// StatusEffectManager.FindCoverer(キャラIDから、そのキャラをかばうキャラを引く)の検証。
// 根拠: Spec-Documents システム/状態効果/README.md(かばう・登場クラス・テストで保証されている挙動)、
//       設計判断/状態効果/README.md D-186(守られる側に付き、付けたキャラ(Source)がかばう)・D-187(Category が Cover のバフで判定)
// 設計書から決めきれず、こう仮定した点:
// - シグネチャは CharacterStatus FindCoverer(string characterId)。設計書は「キャラIDから、そのキャラをかばうキャラを引く。いなければ null」とだけ書いており、
//   戻り値の型は ActiveStatusEffect.Source と同じ CharacterStatus とした
// - 「同じチーム」は、かばうが付いているキャラ(引数のID)と付けたキャラ(Source)の CharacterStatus.Team の比較とした
public class StatusEffectManager_FindCoverer_Test
{
    List<Object> _created;
    StatusEffectManager _manager;
    CharacterStatus _covered;  // かばうが付く味方
    CharacterStatus _knight;   // かばうを付ける味方(騎士)
    CharacterStatus _knight2;  // 2人目のかばうを付ける味方
    CharacterStatus _enemy;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        CreateContext();
    }

    [TearDown]
    public void TearDown()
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

    // ---- かばうキャラが見つかる ----

    // かばうが付いていて、付けたキャラが生きている別の味方なら、そのキャラを返す
    [Test]
    public void FindCoverer_かばうが付いていれば付けたキャラを返す()
    {
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう"), _knight);

        Assert.AreSame(_knight, _manager.FindCoverer(_covered.Id));
    }

    // かばうの他に Category が Cover でないバフが後から付いていても、かばうの付けたキャラを返す(かばうのうち一番新しいものを見る)
    [Test]
    public void FindCoverer_かばうより新しい別分類のバフがあってもかばうの付けたキャラを返す()
    {
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう"), _knight);
        _manager.TryApply(_covered.Id, CreateBuff("加速", BuffCategory.Other), _knight2);

        Assert.AreSame(_knight, _manager.FindCoverer(_covered.Id));
    }

    // ---- 複数のかばう ----

    // かばうが2つ付いていれば、付与順が新しい方の付けたキャラを返す(騎士1→騎士2の順に付与)
    [Test]
    public void FindCoverer_複数付いていれば付与順が新しい方の付けたキャラを返す()
    {
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう"), _knight);
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう2"), _knight2);

        Assert.AreSame(_knight2, _manager.FindCoverer(_covered.Id));
    }

    // 付与の順を逆にすると、返るキャラも逆になる(並び順やキャラの順ではなく付与順で決まる。騎士2→騎士1の順に付与)
    [Test]
    public void FindCoverer_付与順を逆にすると新しい方の付けたキャラが返る()
    {
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう2"), _knight2);
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう"), _knight);

        Assert.AreSame(_knight, _manager.FindCoverer(_covered.Id));
    }

    // 一番新しいかばうの付けたキャラが戦闘不能なら、古い方のかばうに頼らず null を返す(D-186: 一番新しいものの Source を条件付きで返す)
    [Test]
    public void FindCoverer_一番新しいかばうの付けたキャラが戦闘不能なら古い方に頼らずnull()
    {
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう"), _knight);
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう2"), _knight2);
        _knight2.SetCurrentHp(0);

        Assert.IsNull(_manager.FindCoverer(_covered.Id));
    }

    // ---- かばうキャラがいない ----

    // 効果が何も付いていなければ null
    [Test]
    public void FindCoverer_効果が何も付いていなければnull()
    {
        Assert.IsNull(_manager.FindCoverer(_covered.Id));
    }

    // 付けたキャラが戦闘不能なら、かばうが付いていても null
    [Test]
    public void FindCoverer_付けたキャラが戦闘不能ならnull()
    {
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう"), _knight);
        _knight.SetCurrentHp(0);

        Assert.IsNull(_manager.FindCoverer(_covered.Id));
    }

    // 付けたキャラが、かばうが付いているキャラ自身なら null
    [Test]
    public void FindCoverer_付けたキャラが付いているキャラ自身ならnull()
    {
        _manager.TryApply(_knight.Id, CreateCoverBuff("かばう"), _knight);

        Assert.IsNull(_manager.FindCoverer(_knight.Id));
    }

    // 付けたキャラが別のチーム(敵)なら null
    [Test]
    public void FindCoverer_付けたキャラが別のチームならnull()
    {
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう"), _enemy);

        Assert.IsNull(_manager.FindCoverer(_covered.Id));
    }

    // 付けたキャラが無い(付与元を渡さない経路で付いた)かばうなら null
    [Test]
    public void FindCoverer_付けたキャラが無いならnull()
    {
        _manager.TryApply(_covered.Id, CreateCoverBuff("かばう"));

        Assert.IsNull(_manager.FindCoverer(_covered.Id));
    }

    // Category が Cover でないバフしか付いていなければ、付けたキャラが条件を満たしていても null(D-187)
    [Test]
    public void FindCoverer_CategoryがCoverでないバフしか無いならnull()
    {
        _manager.TryApply(_covered.Id, CreateBuff("加速", BuffCategory.Other), _knight);

        Assert.IsNull(_manager.FindCoverer(_covered.Id));
    }

    // ---- helpers ----

    void CreateContext()
    {
        var coveredAsset = CreatePlayerAsset("Covered");
        var knightAsset = CreatePlayerAsset("Knight");
        var knight2Asset = CreatePlayerAsset("Knight2");
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 10f;
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        _created.Add(enemyAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair>
            {
                new PlayerDataPositionPair(coveredAsset, 0),
                new PlayerDataPositionPair(knightAsset, 1),
                new PlayerDataPositionPair(knight2Asset, 2),
            },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        _manager = new StatusEffectManager(turnManager, battleMemberManager);

        var characters = battleMemberManager.Characters;
        foreach (var character in characters)
        {
            character.SetCurrentHp(100);
        }
        _covered = characters.Single(c => c.Name == "Covered");
        _knight = characters.Single(c => c.Name == "Knight");
        _knight2 = characters.Single(c => c.Name == "Knight2");
        _enemy = characters.Single(c => c.Team == CharacterTeam.Enemy);
    }

    PlayerDataAsset CreatePlayerAsset(string name)
    {
        var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        asset.Name = name;
        asset.Speed = 10f;
        asset.HP = 100;
        EnsureId(asset);
        _created.Add(asset);
        return asset;
    }

    BuffDataAsset CreateCoverBuff(string name) => CreateBuff(name, BuffCategory.Cover);

    BuffDataAsset CreateBuff(string name, BuffCategory category)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 7;
        asset.Category = category;
        _created.Add(asset);
        return asset;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
