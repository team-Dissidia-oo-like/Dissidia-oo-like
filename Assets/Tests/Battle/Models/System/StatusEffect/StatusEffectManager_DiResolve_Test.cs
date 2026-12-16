using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using VContainer;

// StatusEffectManagerを、戦闘シーンのDI(BattleLifetimeScope.Configure)と同じ登録の仕方をしたContainerBuilderから解決できるかを確かめる回帰テスト。
// 他のテストはnewで直接作っているため、VContainerがどのコンストラクタを選ぶかを確かめられない。
// 以前、引数の多いprivateコンストラクタを足したところVContainerがそちらを選んで解決に失敗し、戦闘画面でキャラクターが出なくなった(ticket-395)。
// BattleSetupDataは本番ではRootLifeTimeScopeが登録するので、ここでは中身を入れたインスタンスを登録して代わりにする。
public class StatusEffectManager_DiResolve_Test
{
    readonly List<Object> _created = new();
    IObjectResolver _resolver;

    [TearDown]
    public void TearDown()
    {
        _resolver?.Dispose();
        _resolver = null;
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // 本番と同じ依存関係を登録したコンテナから、例外なくStatusEffectManagerを解決できる
    [Test]
    public void Resolve_本番と同じ登録から例外なく解決できる()
    {
        _resolver = BuildResolver();

        StatusEffectManager manager = null;
        Assert.DoesNotThrow(() => manager = _resolver.Resolve<StatusEffectManager>());
        Assert.IsNotNull(manager);
    }

    // 解決したStatusEffectManagerが、コンテナのTurnManagerの手番の終わりに反応して持続ターンを減らす(=公開コンストラクタで作られている)
    [Test]
    public void Resolve_解決したインスタンスがTurnManagerの手番の終わりで持続ターンを減らす()
    {
        _resolver = BuildResolver();
        var manager = _resolver.Resolve<StatusEffectManager>();
        var turnManager = _resolver.Resolve<TurnManager>();
        var player = FindPlayer(_resolver.Resolve<BattleMemberManager>());
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = "加速";
        buff.DurationTurns = 2;
        buff.Frame = EffectFrame.Silver;
        _created.Add(buff);
        manager.TryApply(player.Id, buff);

        turnManager.EndTurn(player);

        Assert.AreEqual(1, manager.GetActiveEffects(player.Id)[0].RemainingTurns);
    }

    // BattleLifetimeScope.ConfigureのModels登録のうち、StatusEffectManagerとその依存先に関わる部分だけを同じ書き方で登録する
    IObjectResolver BuildResolver()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance(CreateBattleSetupData());
        builder.Register<BattleMemberManager>(Lifetime.Singleton);
        builder.Register<TurnOrderCalculator>(Lifetime.Singleton);
        builder.Register<TurnManager>(Lifetime.Singleton);
        builder.Register<StatusEffectManager>(Lifetime.Singleton);
        return builder.Build();
    }

    BattleSetupData CreateBattleSetupData()
    {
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
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });
        return battleSetupData;
    }

    static CharacterStatus FindPlayer(BattleMemberManager battleMemberManager)
    {
        foreach (var character in battleMemberManager.Characters)
        {
            if (character.Team == CharacterTeam.Player)
            {
                return character;
            }
        }
        Assert.Fail("味方キャラが見つからない");
        return null;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとDictionaryのキーに使えないため、明示的に呼び出す
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
