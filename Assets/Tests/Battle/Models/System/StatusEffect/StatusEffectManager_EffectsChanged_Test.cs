using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// StatusEffectManager.EffectsChanged(効果の一覧が変わったキャラのIDを流す通知)の発火条件を検証する。
// 設計上、1回の操作で複数回流れることがあり、購読側は回数や差分に意味を持たせない(流れてきたIDの今の一覧を読み直す)。
// そのため本テストでは「流れた回数」ではなく「どのIDが流れたか/流れなかったか」と
// 「流れた時点で一覧が更新済みであること」を検証する。
public class StatusEffectManager_EffectsChanged_Test
{
    List<Object> _created;
    StatusEffectManager _manager;
    TurnManager _turnManager;
    CharacterStatus _player;
    CharacterStatus _enemy;
    List<string> _received;
    System.IDisposable _subscription;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        (_manager, _turnManager, _player, _enemy) = CreateManagerWithCharacters(_created);
        _received = new List<string>();
        _subscription = _manager.EffectsChanged.Subscribe(id => _received.Add(id));
    }

    [TearDown]
    public void TearDown()
    {
        _subscription?.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // 空き枠への新規付与で、付与されたキャラのIDが流れる
    [Test]
    public void TryApply_新規付与で対象キャラのIDが流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        CollectionAssert.Contains(_received, _player.Id);
    }

    // 付与の通知には、一覧が変わっていない別キャラのIDは含まれない
    [Test]
    public void TryApply_一覧が変わっていない別キャラのIDは流れない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        CollectionAssert.DoesNotContain(_received, _enemy.Id);
    }

    // 通知が流れた時点で、GetActiveEffectsは付与後の一覧を返す(購読側が読み直して最新の一覧を得られる)
    [Test]
    public void TryApply_通知時点でGetActiveEffectsが付与後の一覧になっている()
    {
        var countsAtNotification = new List<int>();
        using var subscription = _manager.EffectsChanged
            .Subscribe(id => countsAtNotification.Add(_manager.GetActiveEffects(id).Count));

        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        Assert.IsNotEmpty(countsAtNotification);
        Assert.AreEqual(1, countsAtNotification.Last());
    }

    // 同名効果の上書き(持続ターンのリセット)でも対象キャラのIDが流れる
    [Test]
    public void TryApply_同名効果の上書きで対象キャラのIDが流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _received.Clear();

        _manager.TryApply(_player.Id, CreateBuff("加速", 5, EffectFrame.Silver));

        CollectionAssert.Contains(_received, _player.Id);
    }

    // 満杯時に無枠を押し出して付与した場合も対象キャラのIDが流れる
    [Test]
    public void TryApply_満杯で押し出しを伴う付与でも対象キャラのIDが流れる()
    {
        FillWithBuffs(_player.Id, 10, EffectFrame.None);
        _received.Clear();

        var result = _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));

        Assert.IsTrue(result, "前提: 無枠の押し出しで付与に成功するはず");
        CollectionAssert.Contains(_received, _player.Id);
    }

    // 満杯で押し出せず付与に失敗した場合は、一覧が変わっていないので何も流れない
    [Test]
    public void TryApply_付与に失敗した場合は何も流れない()
    {
        FillWithBuffs(_player.Id, 10, EffectFrame.Silver);
        _received.Clear();

        var result = _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));

        Assert.IsFalse(result, "前提: 満杯・無枠なし・新規が無枠なので付与に失敗するはず");
        CollectionAssert.IsEmpty(_received);
    }

    // Removeで効果を明示的に解除すると対象キャラのIDが流れる
    [Test]
    public void Remove_解除で対象キャラのIDが流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var active = _manager.GetActiveEffects(_player.Id)[0];
        _received.Clear();

        _manager.Remove(_player.Id, active);

        CollectionAssert.Contains(_received, _player.Id);
    }

    // TryRemoveEffectで指定した効果を取り除くと対象キャラのIDが流れる
    [Test]
    public void TryRemoveEffect_取り除けた場合に対象キャラのIDが流れる()
    {
        var buff = CreateBuff("加速", 3, EffectFrame.Silver);
        _manager.TryApply(_player.Id, buff);
        _received.Clear();

        var result = _manager.TryRemoveEffect(_player.Id, buff);

        Assert.IsTrue(result, "前提: 付与済みの効果なので取り除けるはず");
        CollectionAssert.Contains(_received, _player.Id);
    }

    // バフを1つ解除できた場合に対象キャラのIDが流れる
    [Test]
    public void TryRemoveOneBuff_解除できた場合に対象キャラのIDが流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _received.Clear();

        var result = _manager.TryRemoveOneBuff(_player.Id);

        Assert.IsTrue(result, "前提: バフを持っているので解除できるはず");
        CollectionAssert.Contains(_received, _player.Id);
    }

    // バフの奪取では、奪われた側のIDが流れる
    [Test]
    public void TryTransferOneBuff_奪われた側のIDが流れる()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _received.Clear();

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        CollectionAssert.Contains(_received, _enemy.Id);
    }

    // バフの奪取では、奪った側のIDも流れる
    [Test]
    public void TryTransferOneBuff_奪った側のIDも流れる()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _received.Clear();

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        CollectionAssert.Contains(_received, _player.Id);
    }

    // バフの全移動では、移した側と移された側の両方のIDが流れる
    [Test]
    public void TransferAllBuffs_移した側と移された側の両方のIDが流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateBuff("気合", 3, EffectFrame.Silver));
        _received.Clear();

        _manager.TransferAllBuffs(_player.Id, _enemy.Id);

        CollectionAssert.Contains(_received, _player.Id);
        CollectionAssert.Contains(_received, _enemy.Id);
    }

    // デバフの全移動では、移した側と移された側の両方のIDが流れる
    [Test]
    public void TransferAllDebuffs_移した側と移された側の両方のIDが流れる()
    {
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));
        _manager.TryApply(_player.Id, CreateDebuff("守備力ダウン", 3, EffectFrame.None));
        _received.Clear();

        _manager.TransferAllDebuffs(_player.Id, _enemy.Id);

        CollectionAssert.Contains(_received, _player.Id);
        CollectionAssert.Contains(_received, _enemy.Id);
    }

    // 手番終了で残りターンが減っただけ(解除は起きない)でも、手番を終えたキャラのIDが流れる
    [Test]
    public void TurnEnded_解除が起きなくても残りターンが減れば手番を終えたキャラのIDが流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _received.Clear();

        _turnManager.EndTurn(_player);

        Assert.AreEqual(1, _manager.GetActiveEffects(_player.Id).Count, "前提: 残り3ターンなので解除されないはず");
        CollectionAssert.Contains(_received, _player.Id);
    }

    // 手番終了の通知時点で、GetActiveEffectsの残りターンは減算後の値になっている
    [Test]
    public void TurnEnded_通知時点で残りターンが減算後の値になっている()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var turnsAtNotification = new List<int>();
        using var subscription = _manager.EffectsChanged
            .Where(id => id == _player.Id)
            .Subscribe(id => turnsAtNotification.Add(_manager.GetActiveEffects(id)[0].RemainingTurns));

        _turnManager.EndTurn(_player);

        Assert.IsNotEmpty(turnsAtNotification);
        Assert.AreEqual(2, turnsAtNotification.Last());
    }

    // 持続ターン切れで効果が解除された場合も、手番を終えたキャラのIDが流れる
    [Test]
    public void TurnEnded_期限切れで解除された場合も手番を終えたキャラのIDが流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("気合", 1, EffectFrame.Silver));
        _received.Clear();

        _turnManager.EndTurn(_player);

        Assert.AreEqual(0, _manager.GetActiveEffects(_player.Id).Count, "前提: 残り1ターンなので解除されるはず");
        CollectionAssert.Contains(_received, _player.Id);
    }

    // 持続ターンは手番を終えたキャラの効果だけ減るので、効果を持つ他キャラのIDは流れない
    [Test]
    public void TurnEnded_手番を終えていないキャラのIDは流れない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_enemy.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));
        _received.Clear();

        _turnManager.EndTurn(_player);

        CollectionAssert.DoesNotContain(_received, _enemy.Id);
    }

    // 既に解除済みの効果をRemoveし直すなど、取り除く対象が無ければ一覧が変わらないので何も流れない
    [Test]
    public void Remove_取り除く対象が無ければ何も流れない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var active = _manager.GetActiveEffects(_player.Id)[0];
        _manager.Remove(_player.Id, active);
        _received.Clear();

        _manager.Remove(_player.Id, active);

        CollectionAssert.IsEmpty(_received);
    }

    // 付いていない効果をTryRemoveEffectで取り除こうとしても、一覧が変わらないので何も流れない
    [Test]
    public void TryRemoveEffect_取り除く対象が無ければ何も流れない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _received.Clear();

        var result = _manager.TryRemoveEffect(_player.Id, CreateBuff("気合", 3, EffectFrame.Silver));

        Assert.IsFalse(result, "前提: 付いていない効果なので取り除けないはず");
        CollectionAssert.IsEmpty(_received);
    }

    // デバフしか持たないキャラにTryRemoveOneBuffしても、解除するバフが無く一覧が変わらないので何も流れない
    [Test]
    public void TryRemoveOneBuff_バフが無ければ何も流れない()
    {
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));
        _received.Clear();

        var result = _manager.TryRemoveOneBuff(_player.Id);

        Assert.IsFalse(result, "前提: バフを持っていないので解除できないはず");
        CollectionAssert.IsEmpty(_received);
    }

    // 奪われる側がバフを持っていなければ、どちらの一覧も変わらないので何も流れない
    [Test]
    public void TryTransferOneBuff_奪うバフが無ければ何も流れない()
    {
        _manager.TryApply(_enemy.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));
        _received.Clear();

        var result = _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.IsFalse(result, "前提: バフを持っていないので奪えないはず");
        CollectionAssert.IsEmpty(_received);
    }

    // 奪ったバフが受け手の枠に入らなかった場合、受け手の一覧は変わらないので受け手のIDは流れない
    [Test]
    public void TryTransferOneBuff_受け手の枠に入らなかった場合は受け手のIDが流れない()
    {
        FillWithBuffs(_player.Id, 10, EffectFrame.Silver);
        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.None));
        _received.Clear();

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.AreEqual(10, _manager.GetActiveEffects(_player.Id).Count, "前提: 受け手は満杯・無枠なしなので付与に失敗するはず");
        Assert.IsFalse(_manager.GetActiveEffects(_player.Id).Any(e => e.Name == "加速"), "前提: 奪ったバフは受け手に入っていないはず");
        CollectionAssert.DoesNotContain(_received, _player.Id);
    }

    // 奪ったバフが受け手の枠に入らなかった場合でも、奪われた側の一覧は変わっているので奪われた側のIDは流れる
    [Test]
    public void TryTransferOneBuff_受け手の枠に入らなかった場合も奪われた側のIDは流れる()
    {
        FillWithBuffs(_player.Id, 10, EffectFrame.Silver);
        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.None));
        _received.Clear();

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.AreEqual(0, _manager.GetActiveEffects(_enemy.Id).Count, "前提: 奪われた側からはバフが取り除かれるはず");
        CollectionAssert.Contains(_received, _enemy.Id);
    }

    // 移すバフが0件(デバフしか持たない)なら、どちらの一覧も変わらないので何も流れない
    [Test]
    public void TransferAllBuffs_移すものが0件なら何も流れない()
    {
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));
        _received.Clear();

        var count = _manager.TransferAllBuffs(_player.Id, _enemy.Id);

        Assert.AreEqual(0, count, "前提: バフを持っていないので移す数は0のはず");
        CollectionAssert.IsEmpty(_received);
    }

    // 移すデバフが0件(バフしか持たない)なら、どちらの一覧も変わらないので何も流れない
    [Test]
    public void TransferAllDebuffs_移すものが0件なら何も流れない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _received.Clear();

        var count = _manager.TransferAllDebuffs(_player.Id, _enemy.Id);

        Assert.AreEqual(0, count, "前提: デバフを持っていないので移す数は0のはず");
        CollectionAssert.IsEmpty(_received);
    }

    // 一度も効果を持ったことのないキャラが手番を終えても、何も流れない
    [Test]
    public void TurnEnded_効果を一度も持っていないキャラの手番終了では何も流れない()
    {
        _turnManager.EndTurn(_player);

        CollectionAssert.IsEmpty(_received);
    }

    // 効果がすべて期限切れで消えた後(効果を1つも持っていない状態)に手番を終えても、何も流れない
    [Test]
    public void TurnEnded_効果がすべて消えた後の手番終了では何も流れない()
    {
        _manager.TryApply(_player.Id, CreateBuff("気合", 1, EffectFrame.Silver));
        _turnManager.EndTurn(_player);
        Assert.AreEqual(0, _manager.GetActiveEffects(_player.Id).Count, "前提: 期限切れで効果が1つも残っていないはず");
        _received.Clear();

        _turnManager.EndTurn(_player);

        CollectionAssert.IsEmpty(_received);
    }

    void FillWithBuffs(string characterId, int count, EffectFrame frame)
    {
        for (var i = 0; i < count; i++)
        {
            _manager.TryApply(characterId, CreateBuff($"バフ{i}", 3, frame));
        }
    }

    BuffDataAsset CreateBuff(string name, int duration, EffectFrame frame)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name, int duration, EffectFrame frame)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    static (StatusEffectManager manager, TurnManager turnManager, CharacterStatus player, CharacterStatus enemy) CreateManagerWithCharacters(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 10f;
        player.HP = 100;
        EnsureId(player);
        created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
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

        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        return (manager, turnManager, playerStatus, enemyStatus);
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
