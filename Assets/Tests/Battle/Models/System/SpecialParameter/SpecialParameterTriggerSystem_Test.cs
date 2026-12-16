using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class SpecialParameterTriggerSystem_Test
{
    readonly List<Object> _created = new();
    readonly List<SpecialParameterTriggerSystem> _systems = new();

    [TearDown]
    public void TearDown()
    {
        foreach (var system in _systems)
        {
            system.Dispose();
        }
        _systems.Clear();

        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // 戦闘開始時(構築時)に、キャラクターデータに設定された特殊パラメータがManagerへ登録される(登録済みならIncrementが効く)
    [Test]
    public void Construct_RegistersParametersOfCharacter()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });

        battle.Manager.Increment(battle.Player.Id, voltage);

        Assert.AreEqual(2, battle.Manager.GetValue(battle.Player.Id, voltage));
    }

    // 特殊パラメータを持たないキャラは登録されないため、Incrementしても初期値のまま
    [Test]
    public void Construct_DoesNotRegister_CharacterWithoutParameters()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });

        battle.Manager.Increment(battle.Enemy.Id, voltage);

        Assert.AreEqual(1, battle.Manager.GetValue(battle.Enemy.Id, voltage));
    }

    // 陣営を区別せず、敵が持つ特殊パラメータも登録される
    [Test]
    public void Construct_RegistersParametersOfEnemy()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(enemyParameters: new() { voltage });

        battle.Manager.Increment(battle.Enemy.Id, voltage);

        Assert.AreEqual(2, battle.Manager.GetValue(battle.Enemy.Id, voltage));
    }

    // 自分の行動が終わると、行動終了時の増加量(1)だけ増える
    [Test]
    public void TurnEnded_IncrementsActorParameterByOne()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });

        battle.TurnManager.EndTurn(battle.Player);

        Assert.AreEqual(2, battle.Manager.GetValue(battle.Player.Id, voltage));
    }

    // 増える量は固定の1ではなく、パラメータごとに設定された行動終了時の増加量に従う
    [Test]
    public void TurnEnded_IncrementsByConfiguredAmount()
    {
        var parameter = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 2);
        var battle = CreateBattle(playerParameters: new() { parameter });

        battle.TurnManager.EndTurn(battle.Player);

        Assert.AreEqual(3, battle.Manager.GetValue(battle.Player.Id, parameter));
    }

    // 行動終了時の増加量が0のパラメータは、行動が終わっても増えない
    [Test]
    public void TurnEnded_DoesNotIncrement_WhenAmountIsZero()
    {
        var parameter = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 0);
        var battle = CreateBattle(playerParameters: new() { parameter });

        battle.TurnManager.EndTurn(battle.Player);

        Assert.AreEqual(1, battle.Manager.GetValue(battle.Player.Id, parameter));
    }

    // 複数の特殊パラメータを持つ場合、それぞれが自分の増加量だけ増える
    [Test]
    public void TurnEnded_IncrementsEachParameterByItsOwnAmount()
    {
        var first = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var second = CreateParameter(initialValue: 0, maxValue: 10, incrementOnOwnTurnEnd: 3);
        var battle = CreateBattle(playerParameters: new() { first, second });

        battle.TurnManager.EndTurn(battle.Player);

        Assert.AreEqual(2, battle.Manager.GetValue(battle.Player.Id, first));
        Assert.AreEqual(3, battle.Manager.GetValue(battle.Player.Id, second));
    }

    // 同じパラメータを持つキャラが複数いても、増えるのは行動したキャラだけ
    [Test]
    public void TurnEnded_DoesNotIncrement_OtherCharacters()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage }, enemyParameters: new() { voltage });

        battle.TurnManager.EndTurn(battle.Player);

        Assert.AreEqual(1, battle.Manager.GetValue(battle.Enemy.Id, voltage));
    }

    // 行動を繰り返すと値が積み上がり、上限値でクランプされる
    [Test]
    public void TurnEnded_Repeated_ClampsAtMaxValue()
    {
        var voltage = CreateParameter(initialValue: 9, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });

        battle.TurnManager.EndTurn(battle.Player);
        battle.TurnManager.EndTurn(battle.Player);

        Assert.AreEqual(10, battle.Manager.GetValue(battle.Player.Id, voltage));
    }

    // 戦闘不能(HPが0)になると、増えていた特殊パラメータが初期値へ戻る
    [Test]
    public void HpReachesZero_ResetsParameterToInitialValue()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });
        battle.TurnManager.EndTurn(battle.Player);
        battle.TurnManager.EndTurn(battle.Player);

        battle.Player.ApplyDamage(battle.Player.MaxHp);

        Assert.AreEqual(1, battle.Manager.GetValue(battle.Player.Id, voltage));
    }

    // HPが1残っている(戦闘不能ではない)うちはリセットされない
    [Test]
    public void HpReducedToOne_DoesNotReset()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });
        battle.TurnManager.EndTurn(battle.Player);

        battle.Player.ApplyDamage(battle.Player.MaxHp - 1);

        Assert.AreEqual(2, battle.Manager.GetValue(battle.Player.Id, voltage));
    }

    // 戦闘不能によるリセットは本人だけで、同じパラメータを持つ他のキャラの値は維持される
    [Test]
    public void HpReachesZero_DoesNotResetOtherCharacters()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage }, enemyParameters: new() { voltage });
        battle.TurnManager.EndTurn(battle.Player);
        battle.TurnManager.EndTurn(battle.Enemy);

        battle.Player.ApplyDamage(battle.Player.MaxHp);

        Assert.AreEqual(2, battle.Manager.GetValue(battle.Enemy.Id, voltage));
    }

    // 自分の行動中に戦闘不能になった場合、その後の行動終了では増えず初期値のまま
    [Test]
    public void TurnEnded_AfterActorDiedDuringOwnTurn_StaysAtInitialValue()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });
        battle.TurnManager.EndTurn(battle.Player);

        battle.Player.ApplyDamage(battle.Player.MaxHp);
        battle.TurnManager.EndTurn(battle.Player);

        Assert.AreEqual(1, battle.Manager.GetValue(battle.Player.Id, voltage));
    }

    // 特殊パラメータを持たないキャラが戦闘不能になっても例外にならない
    [Test]
    public void HpReachesZero_ForCharacterWithoutParameters_DoesNotThrow()
    {
        var battle = CreateBattle();

        Assert.DoesNotThrow(() => battle.Enemy.ApplyDamage(battle.Enemy.MaxHp));
    }

    // Dispose後は、行動が終わっても増えない(TurnEndedの購読が解除されている)
    [Test]
    public void Dispose_StopsIncrementOnTurnEnded()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });

        battle.System.Dispose();
        battle.TurnManager.EndTurn(battle.Player);

        Assert.AreEqual(1, battle.Manager.GetValue(battle.Player.Id, voltage));
    }

    // Dispose後は、戦闘不能になってもリセットされない(HPの購読が解除されている)
    [Test]
    public void Dispose_StopsResetOnHpReachesZero()
    {
        var voltage = CreateParameter(initialValue: 1, maxValue: 10, incrementOnOwnTurnEnd: 1);
        var battle = CreateBattle(playerParameters: new() { voltage });
        battle.TurnManager.EndTurn(battle.Player);

        battle.System.Dispose();
        battle.Player.ApplyDamage(battle.Player.MaxHp);

        Assert.AreEqual(2, battle.Manager.GetValue(battle.Player.Id, voltage));
    }

    // プレイヤー1人・敵1人の戦闘を組み立て、SpecialParameterTriggerSystemを構築する
    Battle CreateBattle(
        List<SpecialParameterDataAsset> playerParameters = null,
        List<SpecialParameterDataAsset> enemyParameters = null)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 10f;
        player.HP = 100;
        player.SpecialParameters = playerParameters ?? new();
        EnsureId(player);
        _created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;
        enemy.HP = 100;
        enemy.SpecialParameters = enemyParameters ?? new();
        EnsureId(enemy);
        _created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new SpecialParameterManager();
        var system = new SpecialParameterTriggerSystem(turnManager, battleMemberManager, manager);
        _systems.Add(system);

        return new Battle
        {
            System = system,
            Manager = manager,
            TurnManager = turnManager,
            Player = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player),
            Enemy = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy),
        };
    }

    SpecialParameterDataAsset CreateParameter(int initialValue, int maxValue, int incrementOnOwnTurnEnd)
    {
        var asset = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        asset.InitialValue = initialValue;
        asset.MaxValue = maxValue;
        asset.IncrementOnOwnTurnEnd = incrementOnOwnTurnEnd;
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

    class Battle
    {
        public SpecialParameterTriggerSystem System;
        public SpecialParameterManager Manager;
        public TurnManager TurnManager;
        public CharacterStatus Player;
        public CharacterStatus Enemy;
    }
}
