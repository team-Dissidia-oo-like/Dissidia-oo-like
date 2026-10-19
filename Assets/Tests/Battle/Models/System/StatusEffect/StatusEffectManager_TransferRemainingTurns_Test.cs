using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// バフの奪取(TryTransferOneBuff)で、移った効果が元の残りターンと付けたキャラを引き継ぐことを、設計書に沿って検証する。
// 根拠: Spec-Documents システム/状態効果/README.md「ゲームとしての仕様」「気をつける点」、
//       設計判断/状態効果/README.md D-109(付与に失敗したら消える)・D-171(残りターンの引き継ぎ)
// 奪取の受け手への付与はTryApplyと同じ枠の規則(同名の上書き・空き枠への追加・満杯での押し出し)を通り、
// 残りターンと付けたキャラだけを元のまま引き継ぐ。付与順(AppliedOrder)は新しい番号になる。
public class StatusEffectManager_TransferRemainingTurns_Test
{
    List<Object> _created;
    StatusEffectManager _manager;
    CharacterStatus _player;
    CharacterStatus _enemy;
    CharacterStatus _otherEnemy;
    TurnManager _turnManager;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        (_manager, _player, _enemy, _otherEnemy) = CreateManager(_created);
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

    // 奪ったバフは、元の持ち主のときの残りターンのまま付く(持続ターンへリセットされない)
    [Test]
    public void TryTransferOneBuff_奪ったバフは元の残りターンを引き継ぐ()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3));
        SetRemainingTurns(_enemy, "加速", 1);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.AreEqual(1, _manager.GetActiveEffects(_player.Id).Single(e => e.Name == "加速").RemainingTurns);
    }

    // 残りターンが持続ターンと同じ(まだ減っていない)なら、その値のまま付く
    [Test]
    public void TryTransferOneBuff_残りターンが減っていなければその値のまま付く()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 4));

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.AreEqual(4, _manager.GetActiveEffects(_player.Id).Single(e => e.Name == "加速").RemainingTurns);
    }

    // 受け手に同名の効果があれば上書きし、残りターンは奪ってきた側の値になる
    [Test]
    public void TryTransferOneBuff_同名を上書きすると奪ってきた側の残りターンになる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", duration: 5));
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 5));
        SetRemainingTurns(_enemy, "加速", 2);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        var effects = _manager.GetActiveEffects(_player.Id).Where(e => e.Name == "加速").ToList();
        Assert.AreEqual(1, effects.Count);
        Assert.AreEqual(2, effects[0].RemainingTurns);
    }

    // 受け手に同名の効果があれば上書きし、付けたキャラ(Source)は奪ってきた側の値になる
    [Test]
    public void TryTransferOneBuff_同名を上書きすると奪ってきた側のSourceになる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速"), _player);
        _manager.TryApply(_enemy.Id, CreateBuff("加速"), _otherEnemy);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.AreSame(_otherEnemy, _manager.GetActiveEffects(_player.Id).Single(e => e.Name == "加速").Source);
    }

    // 受け手が満杯で無枠の効果があれば、TryApplyと同じく直近の無枠を押し出して入り、残りターンは引き継ぐ
    [Test]
    public void TryTransferOneBuff_満杯なら無枠を押し出して入り残りターンを引き継ぐ()
    {
        FillWithBuffs(_player, 9, EffectFrame.Silver);
        _manager.TryApply(_player.Id, CreateBuff("無枠のバフ", frame: EffectFrame.None));
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3));
        SetRemainingTurns(_enemy, "加速", 1);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        var effects = _manager.GetActiveEffects(_player.Id);
        Assert.AreEqual(10, effects.Count);
        Assert.IsFalse(effects.Any(e => e.Name == "無枠のバフ"));
        Assert.AreEqual(1, effects.Single(e => e.Name == "加速").RemainingTurns);
    }

    // 受け手が満杯で押し出せる効果も無ければ、奪ったバフは受け手に入らず、元の持ち主にも戻らない(消滅する)
    [Test]
    public void TryTransferOneBuff_枠に入らなければ消滅し元の持ち主にも戻らない()
    {
        FillWithBuffs(_player, 10, EffectFrame.Silver);
        _manager.TryApply(_enemy.Id, CreateBuff("加速", frame: EffectFrame.Silver));
        SetRemainingTurns(_enemy, "加速", 1);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.IsFalse(_manager.GetActiveEffects(_player.Id).Any(e => e.Name == "加速"));
        Assert.IsFalse(_manager.GetActiveEffects(_enemy.Id).Any(e => e.Name == "加速"));
    }

    // 奪ったバフの付与順(AppliedOrder)は新しい番号になり、受け手の既存の効果より新しい
    [Test]
    public void TryTransferOneBuff_奪ったバフの付与順は新しい番号になる()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速"));
        _manager.TryApply(_player.Id, CreateBuff("自分のバフ"));
        var ownOrder = _manager.GetActiveEffects(_player.Id).Single(e => e.Name == "自分のバフ").AppliedOrder;

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.Greater(_manager.GetActiveEffects(_player.Id).Single(e => e.Name == "加速").AppliedOrder, ownOrder);
    }

    // 奪ったバフは引き継いだ残りターンで減っていき、0になった手番の終わりで解除される
    [Test]
    public void TryTransferOneBuff_引き継いだ残りターンで期限切れになる()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3));
        SetRemainingTurns(_enemy, "加速", 1);
        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        _turnManager.EndTurn(_player);

        Assert.IsFalse(_manager.GetActiveEffects(_player.Id).Any(e => e.Name == "加速"));
    }

    void SetRemainingTurns(CharacterStatus character, string name, int remainingTurns) =>
        _manager.GetActiveEffects(character.Id).Single(e => e.Name == name).RemainingTurns = remainingTurns;

    void FillWithBuffs(CharacterStatus character, int count, EffectFrame frame)
    {
        for (var i = 0; i < count; i++)
        {
            _manager.TryApply(character.Id, CreateBuff($"埋め{i}", frame: frame));
        }
    }

    BuffDataAsset CreateBuff(string name, int duration = 3, EffectFrame frame = EffectFrame.Silver)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    (StatusEffectManager, CharacterStatus player, CharacterStatus enemy, CharacterStatus otherEnemy) CreateManager(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 10f;
        player.HP = 100;
        EnsureId(player);
        created.Add(player);

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < 2; i++)
        {
            var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemy.Name = $"Enemy{i}";
            enemy.Speed = 10f;
            enemy.HP = 100;
            EnsureId(enemy);
            created.Add(enemy);
            enemyPairs.Add(new EnemyDataPositionPair(enemy, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) }, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new StatusEffectManager(_turnManager, battleMemberManager);

        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        return (manager, playerStatus, enemies[0], enemies[1]);
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
