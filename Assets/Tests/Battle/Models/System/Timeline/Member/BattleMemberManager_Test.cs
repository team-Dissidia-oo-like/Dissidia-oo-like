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
        enemy.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = 42, ReleaseCondition = releaseCondition, ReleaseMessage = "解除された！" } };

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
}
