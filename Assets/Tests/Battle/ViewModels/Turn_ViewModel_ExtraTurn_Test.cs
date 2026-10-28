using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// Turn_ViewModel が ExtraTurnActor(追加ターン中の本人)を、TurnManager のものをそのまま中継して公開することの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/ターン進行.md(登場クラス Turn_ViewModel: UpcomingTurns・ExtraTurnActor をViewへ中継)、
//       設計判断/ターン進行.md D-223
// 設計書から決めきれず、こう仮定した点: Turn_ViewModel.ExtraTurnActor は TurnManager.ExtraTurnActor と同じ ReadOnlyReactiveProperty(UpcomingTurns と同じ薄いパススルー)
public class Turn_ViewModel_ExtraTurn_Test
{
    ReductionBattleFixture _f;
    TurnManager _turnManager;
    Turn_ViewModel _viewModel;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _f.AssertParticipants(_f.Characters.ToArray());
        _turnManager = _f.TurnManager;
        _viewModel = new Turn_ViewModel(_turnManager);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // TurnManager.ExtraTurnActor と同一のインスタンスをそのまま公開している(薄いパススルー)
    [Test]
    public void ExtraTurnActor_TurnManagerと同じインスタンスを公開する()
    {
        Assert.AreSame(_turnManager.ExtraTurnActor, _viewModel.ExtraTurnActor);
    }

    // 追加ターンの開始と手番の終わりが、ViewModel経由の購読者にも null → 本人 → null の順で届く
    [Test]
    public void ExtraTurnActor_購読者に追加ターンの開始と終了が届く()
    {
        var actor = _turnManager.AdvanceTurn();
        _f.AssertParticipants(actor);
        var received = new List<CharacterStatus>();
        using var subscription = _viewModel.ExtraTurnActor.Subscribe(received.Add);

        _turnManager.BeginExtraTurn(actor);
        _turnManager.EndTurn(actor);

        CollectionAssert.AreEqual(new CharacterStatus[] { null, actor, null }, received);
    }
}
