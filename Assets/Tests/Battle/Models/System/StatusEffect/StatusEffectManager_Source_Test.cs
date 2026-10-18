using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// 状態効果が付与したキャラ(ActiveStatusEffect.Source)を覚え、奪取・移動でも引き継ぐことを、
// 設計書(Spec-Documents システム/状態効果/README.md・設計判断/状態効果/トラップ.md D-160)に沿って検証する。
// 設計書に無い前提(シグネチャの細部):
// - StatusEffectManager.TryApply(string characterId, StatusEffectDataAsset effect, CharacterStatus source = null)。第3引数が付与したキャラ
// - ActiveStatusEffect.Source は CharacterStatus 型の読み取り専用プロパティ
public class StatusEffectManager_Source_Test
{
    List<Object> _created;
    StatusEffectManager _manager;
    CharacterStatus _player;
    CharacterStatus _enemy;
    CharacterStatus _third; // 奪取・移動の当事者とは別の、付与したキャラとして使う味方

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        (_manager, _, _player, _enemy, _third) = CreateManagerWithTurnManager();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // 付与したキャラを渡して付与すると、その効果のSourceに付与したキャラが記録される
    [Test]
    public void TryApply_付与したキャラを渡すとSourceに記録される()
    {
        _manager.TryApply(_enemy.Id, CreateDebuff("（トラップ）サンダークレイモア"), _player);

        Assert.AreSame(_player, _manager.GetActiveEffects(_enemy.Id).Single().Source);
    }

    // 付与したキャラを渡さずに付与すると、Sourceはnullになる
    [Test]
    public void TryApply_付与したキャラを渡さないとSourceはnull()
    {
        _manager.TryApply(_enemy.Id, CreateDebuff("攻撃力ダウン"));

        Assert.IsNull(_manager.GetActiveEffects(_enemy.Id).Single().Source);
    }

    // 自分自身を付与したキャラとして渡す(自己バフ)と、Sourceは自分になる
    [Test]
    public void TryApply_自分を付与したキャラとして渡すとSourceは自分()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速"), _player);

        Assert.AreSame(_player, _manager.GetActiveEffects(_player.Id).Single().Source);
    }

    // 満杯の枠で無枠を押し出して付与した場合も、新しい効果のSourceに付与したキャラが記録される
    [Test]
    public void TryApply_押し出しで付与した効果にもSourceが記録される()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount; i++)
        {
            _manager.TryApply(_enemy.Id, CreateDebuff($"無枠{i}"));
        }

        _manager.TryApply(_enemy.Id, CreateDebuff("（トラップ）コメット"), _player);

        var applied = _manager.GetActiveEffects(_enemy.Id).Single(e => e.Name == "（トラップ）コメット");
        Assert.AreSame(_player, applied.Source);
    }

    // バフを1つ奪っても、奪った側に入ったバフのSourceは元の付与したキャラのまま(奪ったキャラにも奪われたキャラにもならない)
    [Test]
    public void TryTransferOneBuff_付与したキャラを引き継ぐ()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速"), _third);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.AreSame(_third, _manager.GetActiveEffects(_player.Id).Single().Source);
    }

    // バフを全て移しても、移した先のバフのSourceは元の付与したキャラのまま
    [Test]
    public void TransferAllBuffs_付与したキャラを引き継ぐ()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速"), _third);
        _manager.TryApply(_enemy.Id, CreateBuff("気合"), _enemy);

        _manager.TransferAllBuffs(_enemy.Id, _player.Id);

        var moved = _manager.GetActiveEffects(_player.Id);
        Assert.AreSame(_third, moved.Single(e => e.Name == "加速").Source);
        Assert.AreSame(_enemy, moved.Single(e => e.Name == "気合").Source);
    }

    // デバフを全て移しても、移した先のデバフ(トラップを含む)のSourceは元の付与したキャラのまま
    [Test]
    public void TransferAllDebuffs_付与したキャラを引き継ぐ()
    {
        _manager.TryApply(_player.Id, CreateDebuff("（トラップ）サンダークレイモア"), _enemy);

        _manager.TransferAllDebuffs(_player.Id, _enemy.Id);

        Assert.AreSame(_enemy, _manager.GetActiveEffects(_enemy.Id).Single().Source);
    }

    // 付与したキャラが記録されていない(null)効果は、移してもnullのまま
    [Test]
    public void TransferAllDebuffs_Sourceがnullの効果は移してもnullのまま()
    {
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン"));

        _manager.TransferAllDebuffs(_player.Id, _enemy.Id);

        Assert.IsNull(_manager.GetActiveEffects(_enemy.Id).Single().Source);
    }

    // 付与したキャラが倒れても、記録されたSourceは消えない
    [Test]
    public void TryApply_付与したキャラが倒れてもSourceは残る()
    {
        _manager.TryApply(_enemy.Id, CreateDebuff("（トラップ）サンダークレイモア"), _player);

        _player.SetCurrentHp(0);

        Assert.AreSame(_player, _manager.GetActiveEffects(_enemy.Id).Single().Source);
    }

    // 持続ターンが減っても、記録されたSourceは変わらない
    [Test]
    public void TurnEnded_持続ターンが減ってもSourceは変わらない()
    {
        var (manager, turnManager, player, enemy, _) = CreateManagerWithTurnManager();
        manager.TryApply(enemy.Id, CreateDebuff("（トラップ）サンダークレイモア", duration: 3), player);

        turnManager.EndTurn(enemy);

        Assert.AreSame(player, manager.GetActiveEffects(enemy.Id).Single().Source);
    }

    // プレイヤー2人(Player・Third)と敵1体を用意する
    (StatusEffectManager manager, TurnManager turnManager, CharacterStatus player, CharacterStatus enemy, CharacterStatus third) CreateManagerWithTurnManager()
    {
        var third = ScriptableObject.CreateInstance<PlayerDataAsset>();
        third.Name = "Third";
        third.Speed = 10f;
        third.HP = 100;
        EnsureId(third);
        _created.Add(third);

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 10f;
        player.HP = 100;
        EnsureId(player);
        _created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;
        enemy.HP = 100;
        EnsureId(enemy);
        _created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0), new PlayerDataPositionPair(third, 1) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new StatusEffectManager(turnManager, battleMemberManager);

        var playerStatus = battleMemberManager.Characters.First(c => c.Name == "Player");
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);
        var thirdStatus = battleMemberManager.Characters.First(c => c.Name == "Third");

        return (manager, turnManager, playerStatus, enemyStatus, thirdStatus);
    }

    BuffDataAsset CreateBuff(string name, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとDictionaryのキーに使えない(nullになる)ため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
