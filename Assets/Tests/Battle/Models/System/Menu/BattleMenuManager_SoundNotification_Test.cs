using System.Collections.Generic;
using NSubstitute;
using NUnit.Framework;
using R3;
using UnityEngine;

// BattleMenuManager.OnConfirmed / OnCanceled を検証する。根拠: ticket-416 実装方針「Modelに足す通知」
[TestFixture]
public class BattleMenuManager_SoundNotification_Test
{
    const int SingleIndex = 0;
    const int SingleAllyIndex = 1;
    const int OutOfRange = 99;

    List<Object> _created;
    CharacterStatus _actor;
    CharacterStatus _enemy;
    BattleMenuManager _battleMenuManager;

    int _confirmed;
    int _canceled;
    CompositeDisposable _subscriptions;

    [SetUp]
    public void Setup()
    {
        _created = new List<Object>();
        _actor = CreateCharacter("actor", CharacterTeam.Player);
        _enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        _actor.Abilities = new List<AbilityDataAsset> { CreateAbility(AbilityTarget.Single), CreateAbility(AbilityTarget.SingleAlly) };

        _battleMenuManager = new BattleMenuManager();
        _confirmed = 0;
        _canceled = 0;
        _subscriptions = new CompositeDisposable();
        _battleMenuManager.OnConfirmed.Subscribe(_ => _confirmed++).AddTo(_subscriptions);
        _battleMenuManager.OnCanceled.Subscribe(_ => _canceled++).AddTo(_subscriptions);
        _battleMenuManager.StartSelection(_actor, new List<CharacterStatus> { _actor, _enemy });
    }

    [TearDown]
    public void TearDown()
    {
        _subscriptions.Dispose();
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // ---- OnConfirmed ----

    // アビリティ選択の開始だけでは流れない
    [Test]
    public void 選択の開始ではOnConfirmedは流れない()
    {
        Assert.AreEqual(0, _confirmed);
    }

    // Singleのアビリティの確定で1回流れる
    [Test]
    public void Singleの確定でOnConfirmedが1回流れる()
    {
        _battleMenuManager.Confirm(SingleIndex, 0);

        Assert.AreEqual(1, _confirmed);
    }

    // SingleAllyのアビリティの確定(味方選択への遷移)で1回流れる
    [Test]
    public void 味方選択への遷移でOnConfirmedが1回流れる()
    {
        _battleMenuManager.Confirm(SingleAllyIndex, 0);

        Assert.AreEqual(1, _confirmed);
    }

    // 味方の確定で1回流れる
    [Test]
    public void 味方の確定でOnConfirmedが1回流れる()
    {
        EnterAllySelect();

        _battleMenuManager.ConfirmAlly(0);

        Assert.AreEqual(1, _confirmed);
    }

    // 使えないアビリティの確定では流れない
    [Test]
    public void 使えないアビリティの確定ではOnConfirmedは流れない()
    {
        var unusable = ScriptableObject.CreateInstance<NeverUsableAbilityDataAsset>();
        _created.Add(unusable);
        _actor.Abilities = new List<AbilityDataAsset> { unusable };
        _battleMenuManager.StartSelection(_actor, new List<CharacterStatus> { _actor, _enemy }, Substitute.For<IAbilityContext>());
        Assert.IsFalse(_battleMenuManager.AbilitySelectElements.CurrentValue[0].IsUsable, "前提: 使えないこと");

        _battleMenuManager.Confirm(0, 0);

        Assert.AreEqual(0, _confirmed);
    }

    // 一覧に無いアビリティの確定では流れない
    [Test]
    public void 一覧に無いアビリティの確定ではOnConfirmedは流れない()
    {
        _battleMenuManager.Confirm(OutOfRange, 0);

        Assert.AreEqual(0, _confirmed);
    }

    // 一覧に無い敵ターゲットでの確定では流れない
    [Test]
    public void 一覧に無い敵での確定ではOnConfirmedは流れない()
    {
        _battleMenuManager.Confirm(SingleIndex, OutOfRange);

        Assert.AreEqual(0, _confirmed);
    }

    // 確定で一覧が消えた後(味方の手番でない)の確定では流れない
    [Test]
    public void 一覧が消えた後の確定ではOnConfirmedは流れない()
    {
        _battleMenuManager.Confirm(SingleIndex, 0);
        _confirmed = 0;

        _battleMenuManager.Confirm(SingleIndex, 0);

        Assert.AreEqual(0, _confirmed);
    }

    // 味方選択中のConfirmは受け付けられないので流れない
    [Test]
    public void 味方選択中のConfirmではOnConfirmedは流れない()
    {
        EnterAllySelect();

        _battleMenuManager.Confirm(SingleIndex, 0);

        Assert.AreEqual(0, _confirmed);
    }

    // 味方選択中でないConfirmAllyは受け付けられないので流れない
    [Test]
    public void 味方選択中でないConfirmAllyではOnConfirmedは流れない()
    {
        _battleMenuManager.ConfirmAlly(0);

        Assert.AreEqual(0, _confirmed);
    }

    // 一覧に無い味方の確定では流れない
    [Test]
    public void 一覧に無い味方の確定ではOnConfirmedは流れない()
    {
        EnterAllySelect();

        _battleMenuManager.ConfirmAlly(OutOfRange);

        Assert.AreEqual(0, _confirmed);
    }

    // 味方選択をやめてもOnConfirmedは流れない
    [Test]
    public void 味方選択をやめてもOnConfirmedは流れない()
    {
        EnterAllySelect();

        _battleMenuManager.CancelAllySelect();

        Assert.AreEqual(0, _confirmed);
    }

    // ---- OnCanceled ----

    // 味方選択をやめると1回流れる
    [Test]
    public void 味方選択をやめるとOnCanceledが1回流れる()
    {
        EnterAllySelect();

        _battleMenuManager.CancelAllySelect();

        Assert.AreEqual(1, _canceled);
    }

    // 味方選択中でなければ、CancelAllySelectを呼んでも流れない
    [Test]
    public void 味方選択中でなければOnCanceledは流れない()
    {
        _battleMenuManager.CancelAllySelect();

        Assert.AreEqual(0, _canceled);
    }

    // やめた後にもう一度CancelAllySelectを呼んでも増えない
    [Test]
    public void 続けてやめてもOnCanceledは増えない()
    {
        EnterAllySelect();
        _battleMenuManager.CancelAllySelect();

        _battleMenuManager.CancelAllySelect();

        Assert.AreEqual(1, _canceled);
    }

    // 味方を確定したときは(味方選択が終わっても)流れない
    [Test]
    public void 味方を確定したときはOnCanceledは流れない()
    {
        EnterAllySelect();

        _battleMenuManager.ConfirmAlly(0);

        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue, "前提: 味方選択が終わっていること");
        Assert.AreEqual(0, _canceled);
    }

    // アビリティの確定ではOnCanceledは流れない
    [TestCase(SingleIndex)]
    [TestCase(SingleAllyIndex)]
    public void アビリティの確定ではOnCanceledは流れない(int abilityIndex)
    {
        _battleMenuManager.Confirm(abilityIndex, 0);

        Assert.AreEqual(0, _canceled);
    }

    void EnterAllySelect()
    {
        _battleMenuManager.Confirm(SingleAllyIndex, 0);
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "前提: 味方選択に入っていること");
        _confirmed = 0;
    }

    AbilityDataAsset CreateAbility(AbilityTarget target)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = target;
        _created.Add(ability);
        return ability;
    }

    static CharacterStatus CreateCharacter(string id, CharacterTeam team) =>
        new CharacterStatus(id, id, null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);

    class NeverUsableAbilityDataAsset : AbilityDataAsset
    {
        public override bool IsUsable(IAbilityContext context) => false;
    }
}
