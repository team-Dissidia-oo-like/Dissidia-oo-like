using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// 追加ターンの公開: TurnManager.ExtraTurnActor(追加ターン中の本人。無いときはnull)を BeginExtraTurn で立て、EndTurn で戻すことの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/ターン進行.md(登場クラス TurnManager・全体の流れ・「気をつける点」)、
//       設計判断/ターン進行.md D-221(追加ターンは同じ手番の続き。ゲージ・行動順は触らない)・D-223(ExtraTurnActor は読み取り専用のリアクティブプロパティ。BeginExtraTurn で立て、EndTurn で戻す)
// 設計書から決めきれず、こう仮定した点:
// - ExtraTurnActor は ReadOnlyReactiveProperty<CharacterStatus>、BeginExtraTurn(CharacterStatus actor) は戻り値なし
// - EndTurn と ExtraTurnActor を戻す順序(TurnEnded の前か後か)は検証しない
public class TurnManager_ExtraTurn_Test
{
    ReductionBattleFixture _f;
    TurnManager _turnManager;
    CharacterStatus _actor;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _turnManager = _f.TurnManager;
        _f.AssertParticipants(_f.Characters.ToArray());
        _actor = _turnManager.AdvanceTurn();
        _f.AssertParticipants(_actor);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // 手番が始まっただけ(追加ターンではない)なら null
    [Test]
    public void ExtraTurnActor_初期状態ではnull()
    {
        Assert.IsNull(_turnManager.ExtraTurnActor.CurrentValue);
    }

    // BeginExtraTurn で、追加ターン中の本人が公開される
    [Test]
    public void BeginExtraTurn_本人がExtraTurnActorになる()
    {
        _turnManager.BeginExtraTurn(_actor);

        Assert.AreSame(_actor, _turnManager.ExtraTurnActor.CurrentValue);
    }

    // 購読者には、初期値(null)→ 本人 → null の順に通知される
    [Test]
    public void ExtraTurnActor_購読者にはnull_本人_nullの順で通知される()
    {
        var received = new List<CharacterStatus>();
        using var subscription = _turnManager.ExtraTurnActor.Subscribe(received.Add);

        _turnManager.BeginExtraTurn(_actor);
        _turnManager.EndTurn(_actor);

        CollectionAssert.AreEqual(new CharacterStatus[] { null, _actor, null }, received);
    }

    // EndTurn で ExtraTurnActor は null に戻る
    [Test]
    public void EndTurn_ExtraTurnActorがnullに戻る()
    {
        _turnManager.BeginExtraTurn(_actor);

        _turnManager.EndTurn(_actor);

        Assert.IsNull(_turnManager.ExtraTurnActor.CurrentValue);
    }

    // 追加ターンでない通常の手番の EndTurn でも、null のまま例外は出ない
    [Test]
    public void EndTurn_追加ターンでなくてもnullのまま()
    {
        Assert.DoesNotThrow(() => _turnManager.EndTurn(_actor));

        Assert.IsNull(_turnManager.ExtraTurnActor.CurrentValue);
    }

    // BeginExtraTurn は手番の終わりではない: TurnEnded を発火せず、先読み(UpcomingTurns)も更新しない
    [Test]
    public void BeginExtraTurn_手番を終わらせず先読みも更新しない()
    {
        var turnEnded = new List<CharacterStatus>();
        _turnManager.TurnEnded += turnEnded.Add;
        var upcomingBefore = _turnManager.UpcomingTurns.CurrentValue;

        _turnManager.BeginExtraTurn(_actor);

        Assert.IsEmpty(turnEnded);
        Assert.AreSame(upcomingBefore, _turnManager.UpcomingTurns.CurrentValue);
    }

    // BeginExtraTurn はゲージに触らない: 全キャラの NextTurnCount が変わらない
    [Test]
    public void BeginExtraTurn_全員のゲージは変わらない()
    {
        var before = _f.Characters.Select(c => c.NextTurnCount).ToArray();

        _turnManager.BeginExtraTurn(_actor);

        CollectionAssert.AreEqual(before, _f.Characters.Select(c => c.NextTurnCount).ToArray());
    }

    // 追加ターンの後の EndTurn は、通常どおり TurnEnded を本人に対して1回だけ発火し、先読みを更新する
    [Test]
    public void EndTurn_追加ターンの後でも手番の終わりは1回だけ()
    {
        var turnEnded = new List<CharacterStatus>();
        _turnManager.TurnEnded += turnEnded.Add;
        var upcomingBefore = _turnManager.UpcomingTurns.CurrentValue;
        _turnManager.BeginExtraTurn(_actor);

        _turnManager.EndTurn(_actor);

        CollectionAssert.AreEqual(new[] { _actor }, turnEnded);
        Assert.AreNotSame(upcomingBefore, _turnManager.UpcomingTurns.CurrentValue);
    }
}
