using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class BattleMemberManager_Test
{
    [Test]
    public void Characters_ContainsPlayersAndEnemiesWithSpeed()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 15f;

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 8f;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.AreEqual(2, battleMemberManager.Characters.Count);
        Assert.IsTrue(battleMemberManager.Characters.Any(c => c.Team == CharacterTeam.Player && c.Name == "Player" && c.Speed == 15f));
        Assert.IsTrue(battleMemberManager.Characters.Any(c => c.Team == CharacterTeam.Enemy && c.Name == "Enemy" && c.Speed == 8f));

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // CharacterDataAssetの属性耐性・攻撃属性耐性がCharacterStatusにそのまま引き継がれる
    [Test]
    public void Characters_CarryOverResistancesFromCharacterDataAsset()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.3f } };
        player.AttackTypeResistance = new List<AttackTypeResistanceEntry> { new() { Type = AttackType.Melee, Value = 0.1f } };

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        Assert.AreEqual(0.3f, playerStatus.GetAttributeResistance(AttributeType.Fire));
        Assert.AreEqual(0.1f, playerStatus.GetAttackTypeResistance(AttackType.Melee));

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // PlayerDataAsset.AbilitiesがCharacterStatus.Abilitiesにそのまま引き継がれる
    [Test]
    public void Characters_CarryOverAbilitiesFromPlayerDataAsset()
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = "ファイア";

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Abilities = new List<AbilityDataAsset> { ability };

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        Assert.AreEqual(1, playerStatus.Abilities.Count);
        Assert.AreSame(ability, playerStatus.Abilities[0]);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
        Object.DestroyImmediate(ability);
    }

    // EnemyDataAsset.Abilitiesを設定しない場合、敵のCharacterStatus.Abilitiesも空のまま
    [Test]
    public void Characters_EnemyAbilities_RemainEmpty_WhenNotAssigned()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.IsEmpty(enemyStatus.Abilities);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // EnemyDataAsset.AbilitiesがCharacterStatus.Abilitiesにそのまま引き継がれる(プレイヤー側と同じ経路)
    [Test]
    public void Characters_CarryOverAbilitiesFromEnemyDataAsset()
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = "たいあたり";

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Abilities = new List<AbilityDataAsset> { ability };

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.AreEqual(1, enemyStatus.Abilities.Count);
        Assert.AreSame(ability, enemyStatus.Abilities[0]);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
        Object.DestroyImmediate(ability);
    }

    // 複数プレイヤーがそれぞれ異なる非0の配置スロット(_position)を持つ場合、各CharacterStatus.PartyIndexにそのまま引き継がれる
    [Test]
    public void Characters_CarryOverPartyIndexFromPosition_ForPlayers()
    {
        var player1 = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player1.Name = "Player1";

        var player2 = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player2.Name = "Player2";

        var player3 = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player3.Name = "Player3";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair>
            {
                new PlayerDataPositionPair(player1, 2),
                new PlayerDataPositionPair(player2, 0),
                new PlayerDataPositionPair(player3, 1),
            },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.AreEqual(2, battleMemberManager.Characters.First(c => c.Name == "Player1").PartyIndex);
        Assert.AreEqual(0, battleMemberManager.Characters.First(c => c.Name == "Player2").PartyIndex);
        Assert.AreEqual(1, battleMemberManager.Characters.First(c => c.Name == "Player3").PartyIndex);

        Object.DestroyImmediate(player1);
        Object.DestroyImmediate(player2);
        Object.DestroyImmediate(player3);
        Object.DestroyImmediate(enemy);
    }

    // 複数の敵がそれぞれ異なる非0の配置スロット(_position)を持つ場合、各CharacterStatus.PartyIndexにそのまま引き継がれる
    [Test]
    public void Characters_CarryOverPartyIndexFromPosition_ForEnemies()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy1 = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy1.Name = "Enemy1";

        var enemy2 = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy2.Name = "Enemy2";

        var enemy3 = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy3.Name = "Enemy3";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair>
            {
                new EnemyDataPositionPair(enemy1, 1),
                new EnemyDataPositionPair(enemy2, 2),
                new EnemyDataPositionPair(enemy3, 0),
            });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.AreEqual(1, battleMemberManager.Characters.First(c => c.Name == "Enemy1").PartyIndex);
        Assert.AreEqual(2, battleMemberManager.Characters.First(c => c.Name == "Enemy2").PartyIndex);
        Assert.AreEqual(0, battleMemberManager.Characters.First(c => c.Name == "Enemy3").PartyIndex);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy1);
        Object.DestroyImmediate(enemy2);
        Object.DestroyImmediate(enemy3);
    }

    // EnemyDataAsset.HpStoppersが未設定(デフォルトの空リスト)の場合、
    // 敵のCharacterStatus.HpStopperはnullのまま(この敵にはHPストッパーが無いものとして扱われる)
    [Test]
    public void Characters_EnemyWithoutReleaseCondition_HpStopperIsNull()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        // enemy.HpStoppersはデフォルト(空リスト)のまま

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.IsNull(enemyStatus.HpStopper);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // EnemyDataAsset.HpStoppersに要素が設定済みの場合、先頭の段のStopHp/ReleaseMessageがそのまま
    // 引き継がれたHpStopperインスタンスが敵のCharacterStatus.HpStopperへ設定される
    [Test]
    public void Characters_EnemyWithReleaseCondition_CarriesOverHpStopperSettings()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var releaseCondition = ScriptableObject.CreateInstance<AttackAttributeReleaseCondition>();

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 42, ReleaseConditions = new[] { releaseCondition }, ReleaseMessage = "解除された！" } };

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.IsNotNull(enemyStatus.HpStopper);
        Assert.AreEqual(42, enemyStatus.HpStopper.StopHp);
        Assert.AreEqual("解除された！", enemyStatus.HpStopper.ReleaseMessage);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
        Object.DestroyImmediate(releaseCondition);
    }

    // プレイヤー側のCharacterStatusはEnemyDataAssetのようなHpStopper設定元を持たないため、常にHpStopperはnullのまま
    [Test]
    public void Characters_Player_HpStopperIsAlwaysNull()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        Assert.IsNull(playerStatus.HpStopper);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // PlayerDataAssetに設定した特殊パラメータの一覧が、プレイヤー側のCharacterStatusへ引き継がれる
    [Test]
    public void Characters_Player_CarryOverSpecialParameters()
    {
        var voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.SpecialParameters = new List<SpecialParameterDataAsset> { voltage };

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        CollectionAssert.AreEqual(new[] { voltage }, playerStatus.SpecialParameters);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
        Object.DestroyImmediate(voltage);
    }

    // 特殊パラメータの持ち主は陣営を区別しないため、EnemyDataAssetに設定した一覧も敵側のCharacterStatusへ引き継がれる
    [Test]
    public void Characters_Enemy_CarryOverSpecialParameters()
    {
        var voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.SpecialParameters = new List<SpecialParameterDataAsset> { voltage };

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        CollectionAssert.AreEqual(new[] { voltage }, enemyStatus.SpecialParameters);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
        Object.DestroyImmediate(voltage);
    }

    // キャラクターデータに特殊パラメータを設定していなければ、CharacterStatus側も空の一覧になる(nullにはならない)
    [Test]
    public void Characters_WithoutSpecialParameters_HasEmptyList()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.IsTrue(battleMemberManager.Characters.All(c => c.SpecialParameters != null && c.SpecialParameters.Count == 0));

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // PlayerDataAsset.ModelPrefabに設定したプレハブが、味方のCharacterStatus.ModelPrefabへ同一インスタンスのまま引き継がれる
    [Test]
    public void Characters_Player_CarryOverModelPrefab()
    {
        var playerModel = new GameObject("PlayerModel");

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.ModelPrefab = playerModel;

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        Assert.AreSame(playerModel, playerStatus.ModelPrefab);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
        Object.DestroyImmediate(playerModel);
    }

    // EnemyDataAsset.ModelPrefabに設定したプレハブが、敵のCharacterStatus.ModelPrefabへ同一インスタンスのまま引き継がれる
    [Test]
    public void Characters_Enemy_CarryOverModelPrefab()
    {
        var enemyModel = new GameObject("EnemyModel");

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.ModelPrefab = enemyModel;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.AreSame(enemyModel, enemyStatus.ModelPrefab);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
        Object.DestroyImmediate(enemyModel);
    }

    // PlayerDataAsset.ModelPrefabが未設定(null)なら、味方のCharacterStatus.ModelPrefabもnullになる
    [Test]
    public void Characters_Player_ModelPrefabIsNull_WhenNotAssigned()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        Assert.IsNull(playerStatus.ModelPrefab);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // EnemyDataAsset.ModelPrefabが未設定(null)なら、敵のCharacterStatus.ModelPrefabもnullになる
    [Test]
    public void Characters_Enemy_ModelPrefabIsNull_WhenNotAssigned()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.IsNull(enemyStatus.ModelPrefab);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // 味方・敵が複数混在する場合でも、各CharacterStatus.ModelPrefabには自分のデータアセットのプレハブが入る(他キャラのものと取り違えない)
    [Test]
    public void Characters_MixedTeams_EachCarriesOwnModelPrefab()
    {
        var playerModel1 = new GameObject("PlayerModel1");
        var playerModel2 = new GameObject("PlayerModel2");
        var enemyModel1 = new GameObject("EnemyModel1");
        var enemyModel2 = new GameObject("EnemyModel2");

        var player1 = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player1.Name = "Player1";
        player1.ModelPrefab = playerModel1;

        var player2 = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player2.Name = "Player2";
        player2.ModelPrefab = playerModel2;

        var enemy1 = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy1.Name = "Enemy1";
        enemy1.ModelPrefab = enemyModel1;

        var enemy2 = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy2.Name = "Enemy2";
        enemy2.ModelPrefab = enemyModel2;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair>
            {
                new PlayerDataPositionPair(player1, 1),
                new PlayerDataPositionPair(player2, 0),
            },
            new List<EnemyDataPositionPair>
            {
                new EnemyDataPositionPair(enemy1, 1),
                new EnemyDataPositionPair(enemy2, 0),
            });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.AreSame(playerModel1, battleMemberManager.Characters.First(c => c.Name == "Player1").ModelPrefab);
        Assert.AreSame(playerModel2, battleMemberManager.Characters.First(c => c.Name == "Player2").ModelPrefab);
        Assert.AreSame(enemyModel1, battleMemberManager.Characters.First(c => c.Name == "Enemy1").ModelPrefab);
        Assert.AreSame(enemyModel2, battleMemberManager.Characters.First(c => c.Name == "Enemy2").ModelPrefab);

        Object.DestroyImmediate(player1);
        Object.DestroyImmediate(player2);
        Object.DestroyImmediate(enemy1);
        Object.DestroyImmediate(enemy2);
        Object.DestroyImmediate(playerModel1);
        Object.DestroyImmediate(playerModel2);
        Object.DestroyImmediate(enemyModel1);
        Object.DestroyImmediate(enemyModel2);
    }

    // 設定済みのキャラと未設定のキャラが混在しても、キャラごとに独立して引き継がれる(未設定のキャラに他キャラのプレハブが入らない)
    [Test]
    public void Characters_AssignedAndUnassignedMixed_EachIndependent()
    {
        var playerModel = new GameObject("PlayerModel");
        var enemyModel = new GameObject("EnemyModel");

        var assignedPlayer = ScriptableObject.CreateInstance<PlayerDataAsset>();
        assignedPlayer.Name = "AssignedPlayer";
        assignedPlayer.ModelPrefab = playerModel;

        var unassignedPlayer = ScriptableObject.CreateInstance<PlayerDataAsset>();
        unassignedPlayer.Name = "UnassignedPlayer";

        var unassignedEnemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        unassignedEnemy.Name = "UnassignedEnemy";

        var assignedEnemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        assignedEnemy.Name = "AssignedEnemy";
        assignedEnemy.ModelPrefab = enemyModel;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair>
            {
                new PlayerDataPositionPair(assignedPlayer, 0),
                new PlayerDataPositionPair(unassignedPlayer, 1),
            },
            new List<EnemyDataPositionPair>
            {
                new EnemyDataPositionPair(unassignedEnemy, 0),
                new EnemyDataPositionPair(assignedEnemy, 1),
            });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.AreSame(playerModel, battleMemberManager.Characters.First(c => c.Name == "AssignedPlayer").ModelPrefab);
        Assert.IsNull(battleMemberManager.Characters.First(c => c.Name == "UnassignedPlayer").ModelPrefab);
        Assert.IsNull(battleMemberManager.Characters.First(c => c.Name == "UnassignedEnemy").ModelPrefab);
        Assert.AreSame(enemyModel, battleMemberManager.Characters.First(c => c.Name == "AssignedEnemy").ModelPrefab);

        Object.DestroyImmediate(assignedPlayer);
        Object.DestroyImmediate(unassignedPlayer);
        Object.DestroyImmediate(unassignedEnemy);
        Object.DestroyImmediate(assignedEnemy);
        Object.DestroyImmediate(playerModel);
        Object.DestroyImmediate(enemyModel);
    }

    // 複数キャラのデータアセットが同じプレハブを参照している場合、どのCharacterStatusにもそのプレハブが複製されずそのまま入る
    [Test]
    public void Characters_SharedModelPrefab_SameInstanceForAll()
    {
        var sharedModel = new GameObject("SharedModel");

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.ModelPrefab = sharedModel;

        var enemy1 = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy1.Name = "Enemy1";
        enemy1.ModelPrefab = sharedModel;

        var enemy2 = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy2.Name = "Enemy2";
        enemy2.ModelPrefab = sharedModel;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair>
            {
                new EnemyDataPositionPair(enemy1, 0),
                new EnemyDataPositionPair(enemy2, 1),
            });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.IsTrue(battleMemberManager.Characters.All(c => ReferenceEquals(c.ModelPrefab, sharedModel)));

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy1);
        Object.DestroyImmediate(enemy2);
        Object.DestroyImmediate(sharedModel);
    }

    // ModelPrefabを設定しても、既存のId/Name/Icon/Team/PartyIndexの引き継ぎ内容は変わらない
    [Test]
    public void Characters_WithModelPrefab_ExistingPropertiesUnchanged()
    {
        var enemyModel = new GameObject("EnemyModel");
        var icon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Icon = icon;
        enemy.ModelPrefab = enemyModel;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 2) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.AreEqual(enemy.Id, enemyStatus.Id);
        Assert.AreEqual("Enemy", enemyStatus.Name);
        Assert.AreSame(icon, enemyStatus.Icon);
        Assert.AreEqual(CharacterTeam.Enemy, enemyStatus.Team);
        Assert.AreEqual(2, enemyStatus.PartyIndex);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
        Object.DestroyImmediate(icon);
        Object.DestroyImmediate(enemyModel);
    }

    // 味方のCharacterStatus.AttributeResistanceはデータアセットのリストと別インスタンス(コピー)で、中身の値は引き継がれる
    [Test]
    public void Characters_Player_AttributeResistanceIsCopyNotSameList()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.3f } };

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        Assert.AreNotSame(player.AttributeResistance, playerStatus.AttributeResistance);
        Assert.AreEqual(0.3f, playerStatus.GetAttributeResistance(AttributeType.Fire), 0.0001f);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // 敵のCharacterStatus.AttributeResistanceもデータアセットのリストと別インスタンス(コピー)で、中身の値は引き継がれる
    [Test]
    public void Characters_Enemy_AttributeResistanceIsCopyNotSameList()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.3f } };

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.AreNotSame(enemy.AttributeResistance, enemyStatus.AttributeResistance);
        Assert.AreEqual(0.3f, enemyStatus.GetAttributeResistance(AttributeType.Fire), 0.0001f);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // 敵にエントリ追加・値変更を行っても、マスターのEnemyDataAsset.AttributeResistanceは書き換わらない
    [Test]
    public void Characters_Enemy_ModifyingStatusResistanceDoesNotChangeMasterData()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.3f } };

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        enemyStatus.AttributeResistance[0] = new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.1f };
        enemyStatus.AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = AttributeType.Water, Value = 0.2f });

        Assert.AreEqual(1, enemy.AttributeResistance.Count);
        Assert.AreEqual(0.3f, enemy.AttributeResistance[0].Value, 0.0001f);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // 味方にエントリ追加・値変更を行っても、マスターのPlayerDataAsset.AttributeResistanceは書き換わらない
    [Test]
    public void Characters_Player_ModifyingStatusResistanceDoesNotChangeMasterData()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.3f } };

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);

        playerStatus.AttributeResistance[0] = new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.1f };
        playerStatus.AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = AttributeType.Water, Value = 0.2f });

        Assert.AreEqual(1, player.AttributeResistance.Count);
        Assert.AreEqual(0.3f, player.AttributeResistance[0].Value, 0.0001f);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // 同じEnemyDataAssetから作られた2体の敵は、AttributeResistanceのリストを共有しない(片方の変更がもう片方に波及しない)
    [Test]
    public void Characters_TwoEnemiesFromSameAsset_DoNotShareResistanceList()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.3f } };

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair>
            {
                new EnemyDataPositionPair(enemy, 0),
                new EnemyDataPositionPair(enemy, 1),
            });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();

        enemies[0].AttributeResistance[0] = new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = -0.5f };

        Assert.AreEqual(2, enemies.Count);
        Assert.AreEqual(0.3f, enemies[1].GetAttributeResistance(AttributeType.Fire), 0.0001f);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }

    // 属性耐性を設定していないデータアセットでも、CharacterStatus.AttributeResistanceはnullにならず空リストになる
    [Test]
    public void Characters_WithoutAttributeResistance_HasEmptyNonNullList()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        Assert.IsTrue(battleMemberManager.Characters.All(c => c.AttributeResistance != null && c.AttributeResistance.Count == 0));

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(enemy);
    }
}
