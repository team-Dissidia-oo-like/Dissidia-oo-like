using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// TurnManager.CurrentActor(今の行動者)が立つ/戻るタイミングを、設計書に沿って検証する。
// 根拠: Spec-Documents システム/ターン進行.md「登場クラス」(AdvanceTurnで立て、EndTurnで戻す)、
//       システム/状態効果/README.md「気をつける点」(手番の外=AdvanceTurnの前・EndTurnの後ではnull)、
//       設計判断/状態効果/README.md D-264(追加ターンは同じ手番の続き)・D-265
// フィクスチャ: 味方1(Speed20)・敵1(Speed10)。最初のAdvanceTurnでは味方が行動する
public class TurnManager_CurrentActor_Test
{
    List<Object> _created;
    BattleMemberManager _battleMemberManager;
    TurnManager _turnManager;
    CharacterStatus _player;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 20f;
        player.HP = 100;
        _created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;
        enemy.HP = 100;
        _created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });
        _battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnManager = new TurnManager(_battleMemberManager, new TurnOrderCalculator());
        _player = _battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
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

    // 生成直後(最初のAdvanceTurnの前)は手番の外なので、CurrentActorはnull
    [Test]
    public void CurrentActor_生成直後はnull()
    {
        Assert.IsNull(_turnManager.CurrentActor);
    }

    // AdvanceTurnの後は、AdvanceTurnが返した行動キャラがCurrentActorになる
    [Test]
    public void CurrentActor_AdvanceTurnの後はその手番の行動者になる()
    {
        var actor = _turnManager.AdvanceTurn();

        Assert.AreSame(actor, _turnManager.CurrentActor);
    }

    // フィクスチャの前提確認を兼ねて、最初の手番の行動者(=CurrentActor)は素早い味方になる
    [Test]
    public void CurrentActor_最初の手番では素早い味方が行動者になる()
    {
        _turnManager.AdvanceTurn();

        Assert.AreSame(_player, _turnManager.CurrentActor);
    }

    // EndTurnの後は手番の外に戻るので、CurrentActorはnullになる
    [Test]
    public void CurrentActor_EndTurnの後はnullに戻る()
    {
        var actor = _turnManager.AdvanceTurn();

        _turnManager.EndTurn(actor);

        Assert.IsNull(_turnManager.CurrentActor);
    }

    // 追加ターンは同じ手番の続きなので、BeginExtraTurnの後もCurrentActorは本人のまま
    [Test]
    public void CurrentActor_追加ターンが始まっても本人のまま()
    {
        var actor = _turnManager.AdvanceTurn();

        _turnManager.BeginExtraTurn(actor);

        Assert.AreSame(actor, _turnManager.CurrentActor);
    }

    // 追加ターンの後のEndTurnでも、CurrentActorはnullに戻る
    [Test]
    public void CurrentActor_追加ターンの後のEndTurnでnullに戻る()
    {
        var actor = _turnManager.AdvanceTurn();
        _turnManager.BeginExtraTurn(actor);

        _turnManager.EndTurn(actor);

        Assert.IsNull(_turnManager.CurrentActor);
    }

    // 次の手番のAdvanceTurnでは、CurrentActorはその次の手番の行動者に切り替わる
    [Test]
    public void CurrentActor_次のAdvanceTurnでは次の行動者になる()
    {
        var first = _turnManager.AdvanceTurn();
        _turnManager.EndTurn(first);

        var second = _turnManager.AdvanceTurn();

        Assert.AreSame(second, _turnManager.CurrentActor);
    }
}
