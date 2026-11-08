using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// 手番中のキャラ自身に付いた効果は、その手番の終わりでは持続ターンを減らさないことを、設計書に沿って検証する。
// 根拠: Spec-Documents システム/状態効果/README.md「ゲームとしての仕様」「全体の流れ」「気をつける点」、
//       設計判断/状態効果/README.md D-264(手番中の本人に付いた効果は、その手番の終わりの1回だけ減らさない。経路は問わない)・
//       D-265(付与・奪取・入れ替えの時点でTurnManager.CurrentActorを読み、付き先が今の行動者なら印を付ける)
// フィクスチャ: 味方2(_actor: Speed30 / _ally: Speed10)・敵1(_enemy: Speed10)。最初のAdvanceTurnでは_actorが行動する。
// 「次の手番の終わり」はEndTurnを直接呼んで表す(TurnEndedは引数のキャラについて発火する)
public class StatusEffectManager_SkipDecrementOnCurrentActor_Test
{
    List<Object> _created;
    StatusEffectManager _manager;
    TurnManager _turnManager;
    CharacterStatus _actor;
    CharacterStatus _ally;
    CharacterStatus _enemy;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        var actor = CreatePlayer("Actor", 30f);
        var ally = CreatePlayer("Ally", 10f);
        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;
        enemy.HP = 100;
        EnsureId(enemy);
        _created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(actor, 0), new PlayerDataPositionPair(ally, 1) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        _manager = new StatusEffectManager(_turnManager, battleMemberManager);

        _actor = battleMemberManager.Characters.Single(c => c.Name == "Actor");
        _ally = battleMemberManager.Characters.Single(c => c.Name == "Ally");
        _enemy = battleMemberManager.Characters.Single(c => c.Team == CharacterTeam.Enemy);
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

    // ---- TryApply ----

    // 手番中の本人にTryApplyで付けた効果は、その手番の終わりでは減らない(持続3のまま)
    [Test]
    public void TryApply_手番中の本人に付けた効果はその手番の終わりで減らない()
    {
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("気合", duration: 3), _actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_actor, "気合"));
    }

    // 手番中の本人に付けた効果も、次の手番の終わりからは通常どおり1ずつ減る
    [Test]
    public void TryApply_手番中の本人に付けた効果は次の手番の終わりから減る()
    {
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("気合", duration: 3), _actor);
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "気合"));
    }

    // 境界: 手番中の本人に付けた持続1の効果は、その手番の終わりでは切れずに残る
    [Test]
    public void TryApply_手番中の本人に付けた持続1の効果はその手番の終わりで切れない()
    {
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("気合", duration: 1), _actor);

        _turnManager.EndTurn(_actor);

        Assert.IsTrue(HasEffect(_actor, "気合"));
    }

    // 境界: 手番中の本人に付けた持続1の効果は、次の手番の終わりで切れる(付いた後に迎える手番の終わり1回ぶん)
    [Test]
    public void TryApply_手番中の本人に付けた持続1の効果は次の手番の終わりで切れる()
    {
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("気合", duration: 1), _actor);
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_actor);

        Assert.IsFalse(HasEffect(_actor, "気合"));
    }

    // 減らないかは付けたキャラ(Source)ではなく付いた時点で手番中のキャラかで決まる: Source無しで付けても減らない
    [Test]
    public void TryApply_Sourceが無くても手番中の本人に付いた効果は減らない()
    {
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("気合", duration: 3));

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_actor, "気合"));
    }

    // 付けたキャラが別のキャラ(例: 味方全体に付ける技を他人が使った)でも、付いた時点で手番中のキャラなら減らない
    [Test]
    public void TryApply_他のキャラが付けても手番中の本人に付いた効果は減らない()
    {
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("風の恵み", duration: 3), _ally);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_actor, "風の恵み"));
    }

    // デバフでも同じ: 手番中の本人に付いたデバフはその手番の終わりで減らない
    [Test]
    public void TryApply_手番中の本人に付いたデバフもその手番の終わりで減らない()
    {
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateDebuff("攻撃力ダウン", duration: 3), _actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_actor, "攻撃力ダウン"));
    }

    // 手番中でないキャラ(味方全体に付けたときの本人以外の味方)に付いた効果は、そのキャラの手番の終わりに従来どおり減る
    [Test]
    public void TryApply_手番中でないキャラに付いた効果はそのキャラの手番の終わりで減る()
    {
        StartActorTurn();
        _manager.TryApply(_ally.Id, CreateBuff("風の恵み", duration: 3), _actor);
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_ally);

        Assert.AreEqual(2, RemainingTurns(_ally, "風の恵み"));
    }

    // 手番中でないキャラに付いた効果は、手番中のキャラの手番の終わりでは減らない(持ち主自身の手番でしか減らない)
    [Test]
    public void TryApply_手番中でないキャラに付いた効果は手番中のキャラの手番の終わりでは減らない()
    {
        StartActorTurn();
        _manager.TryApply(_ally.Id, CreateBuff("風の恵み", duration: 3), _actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_ally, "風の恵み"));
    }

    // 手番の外(最初のAdvanceTurnの前)に付いた効果は、従来どおり次の手番の終わりに減る
    [Test]
    public void TryApply_AdvanceTurnの前に付いた効果はその手番の終わりで減る()
    {
        _manager.TryApply(_actor.Id, CreateBuff("加速", duration: 3), _actor);
        StartActorTurn();

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // 手番の外(EndTurnの後、次のAdvanceTurnの前)に付いた効果は、従来どおり次の手番の終わりに減る
    [Test]
    public void TryApply_EndTurnの後に付いた効果は次の手番の終わりで減る()
    {
        StartActorTurn();
        _turnManager.EndTurn(_actor);
        _manager.TryApply(_actor.Id, CreateBuff("加速", duration: 3), _actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // 手番の前から付いていた効果は、手番中に別の効果が付いても、その手番の終わりで従来どおり減る(印は効果ごと)
    [Test]
    public void TryApply_手番の前から付いていた効果は手番中に別の効果が付いても減る()
    {
        _manager.TryApply(_actor.Id, CreateBuff("加速", duration: 3), _actor);
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("気合", duration: 3), _actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // 手番の前から付いていた効果と手番中に付いた効果が並んでいても、手番中に付いた方は減らない
    [Test]
    public void TryApply_手番の前から付いていた効果があっても手番中に付いた効果は減らない()
    {
        _manager.TryApply(_actor.Id, CreateBuff("加速", duration: 3), _actor);
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("気合", duration: 3), _actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_actor, "気合"));
    }

    // 追加ターンは同じ手番の続きなので、追加ターン中に付いた効果もその手番の終わりでは減らない
    [Test]
    public void TryApply_追加ターン中に本人に付いた効果はその手番の終わりで減らない()
    {
        StartActorTurn();
        _turnManager.BeginExtraTurn(_actor);
        _manager.TryApply(_actor.Id, CreateBuff("気合", duration: 3), _actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_actor, "気合"));
    }

    // 同名上書き: 手番の前から付いていた同名の効果を手番中に上書きすると、新しい持続ターンになり、その手番の終わりでは減らない
    [Test]
    public void TryApply_手番中に同名を上書きすると新しい持続ターンのままその手番の終わりで減らない()
    {
        _manager.TryApply(_actor.Id, CreateBuff("加速", duration: 3), _actor);
        StartActorTurn();
        _manager.TryApply(_actor.Id, CreateBuff("加速", duration: 5), _actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(5, RemainingTurns(_actor, "加速"));
    }

    // 同名上書き: 手番中でないキャラの同名の効果を上書きした場合は、そのキャラの手番の終わりに新しい持続ターンから減る
    [Test]
    public void TryApply_手番中でないキャラの同名を上書きするとそのキャラの手番の終わりで減る()
    {
        _manager.TryApply(_ally.Id, CreateBuff("加速", duration: 3), _ally);
        StartActorTurn();
        _manager.TryApply(_ally.Id, CreateBuff("加速", duration: 5), _actor);
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_ally);

        Assert.AreEqual(4, RemainingTurns(_ally, "加速"));
    }

    // 満杯での押し出し: 手番中の本人に、無枠を押し出して入った効果も、その手番の終わりでは減らない
    [Test]
    public void TryApply_手番中に押し出して入った効果もその手番の終わりで減らない()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount; i++)
        {
            _manager.TryApply(_actor.Id, CreateBuff($"無枠{i}", duration: 3, frame: EffectFrame.None));
        }
        StartActorTurn();
        Assert.IsTrue(_manager.TryApply(_actor.Id, CreateBuff("気合", duration: 3), _actor), "前提: 無枠を押し出して付いたはず");

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_actor, "気合"));
    }

    // 付与に失敗した場合(満杯で押し出せない)、手番の前から付いていた効果はその手番の終わりで従来どおり減る
    [Test]
    public void TryApply_手番中の付与が失敗しても既存の効果はその手番の終わりで減る()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount; i++)
        {
            _manager.TryApply(_actor.Id, CreateBuff($"金枠{i}", duration: 3, frame: EffectFrame.Gold));
        }
        StartActorTurn();
        Assert.IsFalse(_manager.TryApply(_actor.Id, CreateBuff("気合", duration: 3), _actor), "前提: 全枠金枠で付与に失敗するはず");

        _turnManager.EndTurn(_actor);

        Assert.IsTrue(_manager.GetActiveEffects(_actor.Id).All(e => e.RemainingTurns == 2));
    }

    // ---- 奪取(TryTransferOneBuff) ----

    // 手番中の本人が奪って自分に移した効果は、引き継いだ残りターンのまま、その手番の終わりでは減らない
    [Test]
    public void TryTransferOneBuff_手番中の本人に移した効果はその手番の終わりで減らない()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        SetRemainingTurns(_enemy, "加速", 2);
        StartActorTurn();
        _manager.TryTransferOneBuff(_enemy.Id, _actor.Id);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // 手番中の本人に移した効果も、次の手番の終わりからは通常どおり減る
    [Test]
    public void TryTransferOneBuff_手番中の本人に移した効果は次の手番の終わりから減る()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        SetRemainingTurns(_enemy, "加速", 2);
        StartActorTurn();
        _manager.TryTransferOneBuff(_enemy.Id, _actor.Id);
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(1, RemainingTurns(_actor, "加速"));
    }

    // 境界: 残り1ターンの効果を手番中の本人に移しても、その手番の終わりでは切れない
    [Test]
    public void TryTransferOneBuff_残り1ターンの効果を手番中の本人に移してもその手番の終わりで切れない()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        SetRemainingTurns(_enemy, "加速", 1);
        StartActorTurn();
        _manager.TryTransferOneBuff(_enemy.Id, _actor.Id);

        _turnManager.EndTurn(_actor);

        Assert.IsTrue(HasEffect(_actor, "加速"));
    }

    // 移した効果の付けたキャラ(Source)が元の持ち主のままでも、付いた時点で手番中のキャラなら減らない(D-264の代替案(b)を採らない)
    [Test]
    public void TryTransferOneBuff_Sourceが元の持ち主のままでも手番中の本人に移した効果は減らない()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        StartActorTurn();
        _manager.TryTransferOneBuff(_enemy.Id, _actor.Id);
        Assert.AreSame(_enemy, _manager.GetActiveEffects(_actor.Id).Single(e => e.Name == "加速").Source, "前提: Sourceは元の持ち主のまま");

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(3, RemainingTurns(_actor, "加速"));
    }

    // 手番中の本人が持つ同名の効果を、奪った効果で上書きすると、移ってきた側の残りターンのままその手番の終わりで減らない
    [Test]
    public void TryTransferOneBuff_手番中の本人の同名を上書きすると移ってきた残りターンのまま減らない()
    {
        _manager.TryApply(_actor.Id, CreateBuff("加速", duration: 5), _actor);
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        SetRemainingTurns(_enemy, "加速", 2);
        StartActorTurn();
        _manager.TryTransferOneBuff(_enemy.Id, _actor.Id);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // 手番中でないキャラへ移した効果は、そのキャラの手番の終わりに従来どおり減る
    [Test]
    public void TryTransferOneBuff_手番中でないキャラに移した効果はそのキャラの手番の終わりで減る()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        StartActorTurn();
        _manager.TryTransferOneBuff(_enemy.Id, _ally.Id);
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_ally);

        Assert.AreEqual(2, RemainingTurns(_ally, "加速"));
    }

    // 手番の外で本人へ移した効果は、従来どおり次の手番の終わりに減る
    [Test]
    public void TryTransferOneBuff_手番の外で移した効果は次の手番の終わりで減る()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        _manager.TryTransferOneBuff(_enemy.Id, _actor.Id);
        StartActorTurn();

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // ---- 入れ替え(ExchangeTeamEffects) ----

    // 手番中の本人が入れ替えで受け取ったバフは、引き継いだ残りターンのまま、その手番の終わりでは減らない
    [Test]
    public void ExchangeTeamEffects_手番中の本人が受け取ったバフはその手番の終わりで減らない()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        SetRemainingTurns(_enemy, "加速", 2);
        StartActorTurn();
        _manager.ExchangeTeamEffects(new[] { _actor.Id }, new[] { _enemy.Id });

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // 手番中の本人が受け取ったバフも、次の手番の終わりからは通常どおり減る
    [Test]
    public void ExchangeTeamEffects_手番中の本人が受け取ったバフは次の手番の終わりから減る()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        SetRemainingTurns(_enemy, "加速", 2);
        StartActorTurn();
        _manager.ExchangeTeamEffects(new[] { _actor.Id }, new[] { _enemy.Id });
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(1, RemainingTurns(_actor, "加速"));
    }

    // 手番中の本人が持つ同名の効果を入れ替えで上書きすると、移ってきた側の残りターンのままその手番の終わりで減らない
    [Test]
    public void ExchangeTeamEffects_手番中の本人の同名を上書きすると移ってきた残りターンのまま減らない()
    {
        _manager.TryApply(_actor.Id, CreateBuff("加速", duration: 5), _actor);
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        SetRemainingTurns(_enemy, "加速", 2);
        StartActorTurn();
        _manager.ExchangeTeamEffects(new[] { _actor.Id }, new[] { _enemy.Id });

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // 入れ替えで手番中でない味方が受け取ったバフは、その味方の手番の終わりに従来どおり減る
    // (敵のバフ2つを、効果の数が少ない相手から配る: 1つ目は並びが先の_actor、2つ目は_ally)
    [Test]
    public void ExchangeTeamEffects_手番中でない味方が受け取ったバフはその味方の手番の終わりで減る()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        _manager.TryApply(_enemy.Id, CreateBuff("攻撃力アップ", duration: 3), _enemy);
        StartActorTurn();
        _manager.ExchangeTeamEffects(new[] { _actor.Id, _ally.Id }, new[] { _enemy.Id });
        Assert.IsTrue(HasEffect(_ally, "攻撃力アップ"), "前提: 2つ目のバフは_allyが受け取っているはず");
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_ally);

        Assert.AreEqual(2, RemainingTurns(_ally, "攻撃力アップ"));
    }

    // 入れ替えで手番中でない敵へ移ったデバフは、その敵の手番の終わりに従来どおり減る
    [Test]
    public void ExchangeTeamEffects_敵へ移ったデバフはその敵の手番の終わりで減る()
    {
        _manager.TryApply(_actor.Id, CreateDebuff("攻撃力ダウン", duration: 3), _enemy);
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        StartActorTurn();
        _manager.ExchangeTeamEffects(new[] { _actor.Id }, new[] { _enemy.Id });
        _turnManager.EndTurn(_actor);

        _turnManager.EndTurn(_enemy);

        Assert.AreEqual(2, RemainingTurns(_enemy, "攻撃力ダウン"));
    }

    // 手番の外で入れ替えて本人が受け取ったバフは、従来どおり次の手番の終わりに減る
    [Test]
    public void ExchangeTeamEffects_手番の外で受け取ったバフは次の手番の終わりで減る()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", duration: 3), _enemy);
        _manager.ExchangeTeamEffects(new[] { _actor.Id }, new[] { _enemy.Id });
        StartActorTurn();

        _turnManager.EndTurn(_actor);

        Assert.AreEqual(2, RemainingTurns(_actor, "加速"));
    }

    // ---- helpers ----

    // 手番を始め(AdvanceTurn)、_actorが行動者であることを前提として確認する
    void StartActorTurn()
    {
        var actor = _turnManager.AdvanceTurn();
        Assert.AreSame(_actor, actor, "前提: 最初の手番は最も素早い_actorのはず");
    }

    int RemainingTurns(CharacterStatus character, string name) =>
        _manager.GetActiveEffects(character.Id).Single(e => e.Name == name).RemainingTurns;

    bool HasEffect(CharacterStatus character, string name) =>
        _manager.GetActiveEffects(character.Id).Any(e => e.Name == name);

    void SetRemainingTurns(CharacterStatus character, string name, int remainingTurns) =>
        _manager.GetActiveEffects(character.Id).Single(e => e.Name == name).RemainingTurns = remainingTurns;

    PlayerDataAsset CreatePlayer(string name, float speed)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = name;
        player.Speed = speed;
        player.HP = 100;
        EnsureId(player);
        _created.Add(player);
        return player;
    }

    BuffDataAsset CreateBuff(string name, int duration, EffectFrame frame = EffectFrame.Silver)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name, int duration, EffectFrame frame = EffectFrame.None)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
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
