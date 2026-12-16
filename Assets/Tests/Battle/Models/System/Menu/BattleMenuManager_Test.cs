using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

[TestFixture]
public class BattleMenuManager_Test
{
    List<Object> _created;
    BattleMenuManager _battleMenuManager;

    [SetUp]
    public void Setup()
    {
        _created = new List<Object>();
        _battleMenuManager = new BattleMenuManager();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // StartSelectionを呼ぶとactorのAbilitiesからAbilitySelectElementsが構築される
    [Test]
    public void StartSelection_BuildsAbilitySelectElements_FromActorAbilities()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var allAlly = CreateAbility(AbilityTarget.AllAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        actor.Abilities = new List<AbilityDataAsset> { single, allAlly };

        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor });

        var elements = _battleMenuManager.AbilitySelectElements.CurrentValue;
        Assert.AreEqual(2, elements.Count);
        Assert.AreSame(single, elements[0].Ability);
        Assert.AreEqual(0, elements[0].Index);
        Assert.AreSame(allAlly, elements[1].Ability);
        Assert.AreEqual(1, elements[1].Index);
    }

    // 敵ターゲット候補はアビリティの種類によらず、生存している敵チーム全員から常に構築される
    [Test]
    public void StartSelection_BuildsEnemyTargetList_RegardlessOfAbility()
    {
        var allAlly = CreateAbility(AbilityTarget.AllAlly); // 敵を対象にしないアビリティでも敵ターゲットは必要
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var aliveEnemy = CreateCharacter("enemy_alive", CharacterTeam.Enemy);
        var deadEnemy = CreateCharacter("enemy_dead", CharacterTeam.Enemy, isAlive: false);
        actor.Abilities = new List<AbilityDataAsset> { allAlly };

        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, aliveEnemy, deadEnemy });

        var targets = _battleMenuManager.EnemyTargetSelectElements.CurrentValue;
        Assert.AreEqual(1, targets.Count, "生存している敵は1体のみのため(死亡している敵が混ざっていると失敗する)");
        Assert.AreSame(aliveEnemy, targets[0].Target);
    }

    // StartSelectionを呼ぶとState B(味方選択)は解除され、通常状態(State A)に戻る
    [Test]
    public void StartSelection_ResetsIsSelectingAllyToFalse()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        var characters = new List<CharacterStatus> { actor, enemy };
        _battleMenuManager.StartSelection(actor, characters);
        _battleMenuManager.Confirm(0, 0);
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "事前条件としてState Bに入っていないとこのテストの意味がないため");

        _battleMenuManager.StartSelection(actor, characters);

        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // Single指定で有効なアビリティ/敵ターゲットindexを渡すと、その場でOnSelectionConfirmedが発火する(AllyTargetはnull)
    [Test]
    public void Confirm_Single_WithValidTarget_FiresImmediately()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { single };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(single, confirmed.Value.Ability);
        Assert.AreSame(enemy, confirmed.Value.EnemyTarget);
        Assert.IsNull(confirmed.Value.AllyTarget);
    }

    // All指定でも有効なアビリティ/敵ターゲットindexを渡すと、その場でOnSelectionConfirmedが発火する(AllyTargetはnull)
    [Test]
    public void Confirm_All_WithValidTarget_FiresImmediately()
    {
        var all = CreateAbility(AbilityTarget.All);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { all };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(all, confirmed.Value.Ability);
        Assert.AreSame(enemy, confirmed.Value.EnemyTarget);
        Assert.IsNull(confirmed.Value.AllyTarget);
    }

    // AllAlly指定でも有効なアビリティ/敵ターゲットindexを渡すと、その場でOnSelectionConfirmedが発火する(味方選択は不要、AllyTargetはnull)
    [Test]
    public void Confirm_AllAlly_WithValidTarget_FiresImmediately()
    {
        var allAlly = CreateAbility(AbilityTarget.AllAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { allAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(allAlly, confirmed.Value.Ability);
        Assert.AreSame(enemy, confirmed.Value.EnemyTarget);
        Assert.IsNull(confirmed.Value.AllyTarget);
    }

    // Confirm(即時確定するSingle/All/AllAlly)成功後は、AbilitySelectElementsが空になることを検証する
    // (Viewが選択終了に合わせて一覧を消すため、確定後は保持しない仕様)
    [Test]
    public void Confirm_OnSuccess_ClearsAbilitySelectElements()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { single };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });
        Assert.AreEqual(1, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件としてアビリティ一覧が構築されていないとこのテストの意味がないため");

        _battleMenuManager.Confirm(0, 0);

        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count);
    }

    // SingleAllyでConfirmがState B(味方選択)へ遷移しただけの段階では、まだAbilitySelectElementsは空にならないことを検証する
    // (Confirmの即時確定パスとは異なり、実際に確定するのはConfirmAlly成功時のため)
    [Test]
    public void Confirm_SingleAlly_EnteringAllySelectState_DoesNotClearAbilitySelectElementsYet()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var ally = CreateCharacter("ally", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, ally, enemy });

        _battleMenuManager.Confirm(0, 0);

        Assert.AreEqual(1, _battleMenuManager.AbilitySelectElements.CurrentValue.Count, "State Bへ遷移しただけではまだ確定していないため一覧は保持されたままのはず");
    }

    // SingleAllyでConfirm→ConfirmAllyの2段階確定が完了した後も、AbilitySelectElementsが空になることを検証する
    [Test]
    public void ConfirmAlly_OnSuccess_ClearsAbilitySelectElements()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var ally = CreateCharacter("ally", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, ally, enemy });
        _battleMenuManager.Confirm(0, 0);

        _battleMenuManager.ConfirmAlly(1);

        Assert.AreEqual(0, _battleMenuManager.AbilitySelectElements.CurrentValue.Count);
    }

    // SingleAlly指定の場合、Confirmでは即座に確定せず、味方選択(State B)へ遷移する
    [Test]
    public void Confirm_SingleAlly_WithValidTarget_EntersAllySelectState_WithoutFiring()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var ally = CreateCharacter("ally", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, ally, enemy });

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsFalse(fired, "SingleAllyは味方選択が完了するまで確定してはいけない");
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue);
        var allyTargets = _battleMenuManager.AllyTargetSelectElements.CurrentValue.Select(e => e.Target).ToList();
        Assert.AreEqual(2, allyTargets.Count, "生存している味方(actor自身とally)2件が対象候補になるべき");
        CollectionAssert.Contains(allyTargets, actor);
        CollectionAssert.Contains(allyTargets, ally);
    }

    // abilityIndexが無効(範囲外)な場合、Confirmは何もしない
    [Test]
    public void Confirm_InvalidAbilityIndex_DoesNothing()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { single };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(99, 0);

        Assert.IsFalse(fired);
    }

    // enemyTargetIndexが候補リストに存在しない(範囲外)場合、Confirmは何もしない
    [Test]
    public void Confirm_InvalidEnemyTargetIndex_DoesNothing()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { single };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 99);

        Assert.IsFalse(fired);
    }

    // State B(味方選択中)にConfirmを呼んでも何も起きない(ConfirmAllyを使うべきところのため)
    [Test]
    public void Confirm_WhileSelectingAlly_DoesNothing()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });
        _battleMenuManager.Confirm(0, 0);
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "事前条件としてState Bに入っていないとこのテストの意味がないため");

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsFalse(fired);
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "State Bのままであるべき");
    }

    // State B中にConfirmAllyで有効な味方indexを渡すと、State AでPendingだったアビリティ・敵ターゲットと合わせてOnSelectionConfirmedが発火する
    [Test]
    public void ConfirmAlly_WithValidTarget_FiresOnSelectionConfirmed_WithPendingAbilityAndEnemyTarget()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var ally = CreateCharacter("ally", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, ally, enemy });
        _battleMenuManager.Confirm(0, 0); // State Bへ遷移(pendingAbility=singleAlly, pendingEnemyTarget=enemy)

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.ConfirmAlly(1); // 味方候補[actor(0), ally(1)]からallyを選択

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(singleAlly, confirmed.Value.Ability);
        Assert.AreSame(enemy, confirmed.Value.EnemyTarget);
        Assert.AreSame(ally, confirmed.Value.AllyTarget);
    }

    // ConfirmAlly成功後はState Bを抜けてState Aに戻る
    [Test]
    public void ConfirmAlly_OnSuccess_ExitsAllySelectState()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });
        _battleMenuManager.Confirm(0, 0);

        _battleMenuManager.ConfirmAlly(0);

        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // allyTargetIndexが候補リストに存在しない(範囲外)場合、ConfirmAllyは何もしない(State Bのままになる)
    [Test]
    public void ConfirmAlly_InvalidTargetIndex_DoesNothing()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });
        _battleMenuManager.Confirm(0, 0);

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.ConfirmAlly(99);

        Assert.IsFalse(fired);
        Assert.IsTrue(_battleMenuManager.IsSelectingAlly.CurrentValue, "確定できなかった場合はState Bのままであるべき");
    }

    // State A(通常状態)中にConfirmAllyを呼んでも何も起きない
    [Test]
    public void ConfirmAlly_WhileNotSelectingAlly_DoesNothing()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { single };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.ConfirmAlly(0);

        Assert.IsFalse(fired);
    }

    // State B中にCancelAllySelectを呼ぶと、確定せずにState Aへ戻る
    [Test]
    public void CancelAllySelect_WhileSelectingAlly_ExitsAllySelectState_WithoutFiring()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });
        _battleMenuManager.Confirm(0, 0);

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.CancelAllySelect();

        Assert.IsFalse(fired);
        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    // State A(通常状態)中にCancelAllySelectを呼んでも何も起きない
    [Test]
    public void CancelAllySelect_WhileNotSelectingAlly_DoesNothing()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        actor.Abilities = new List<AbilityDataAsset> { single };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor });

        _battleMenuManager.CancelAllySelect();

        Assert.IsFalse(_battleMenuManager.IsSelectingAlly.CurrentValue);
    }

    AbilityDataAsset CreateAbility(AbilityTarget target)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Target = target;
        _created.Add(ability);
        return ability;
    }

    static CharacterStatus CreateCharacter(string id, CharacterTeam team, bool isAlive = true)
    {
        var status = new CharacterStatus(id, id, null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
        if (!isAlive)
        {
            status.SetCurrentHp(0);
        }
        return status;
    }
}
