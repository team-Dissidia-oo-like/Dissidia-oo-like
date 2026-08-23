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
        var all = CreateAbility(AbilityTarget.All);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        actor.Abilities = new List<AbilityDataAsset> { single, all };

        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor });

        var elements = _battleMenuManager.AbilitySelectElements.CurrentValue;
        Assert.AreEqual(2, elements.Count);
        Assert.AreSame(single, elements[0].Ability);
        Assert.AreEqual(0, elements[0].Index);
        Assert.AreSame(all, elements[1].Ability);
        Assert.AreEqual(1, elements[1].Index);
    }

    // StartSelection直後、先頭アビリティ(index0)の対象候補が自動的に構築されている(OnAbilityHighlighted(0)が内部で呼ばれる)
    [Test]
    public void StartSelection_BuildsInitialTargetList_ForFirstAbility()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { single };

        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        var targets = _battleMenuManager.TargetSelectElements.CurrentValue;
        Assert.AreEqual(1, targets.Count);
        Assert.AreSame(enemy, targets[0].Target);
    }

    // Single指定のアビリティをハイライトすると、対象候補は生存している敵チームのみになる(自チーム・戦闘不能を除外)
    [Test]
    public void OnAbilityHighlighted_Single_TargetsAliveEnemiesOnly()
    {
        var single = CreateAbility(AbilityTarget.Single);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var aliveAlly = CreateCharacter("ally", CharacterTeam.Player);
        var aliveEnemy = CreateCharacter("enemy_alive", CharacterTeam.Enemy);
        var deadEnemy = CreateCharacter("enemy_dead", CharacterTeam.Enemy, isAlive: false);
        actor.Abilities = new List<AbilityDataAsset> { single };
        var characters = new List<CharacterStatus> { actor, aliveAlly, aliveEnemy, deadEnemy };

        _battleMenuManager.StartSelection(actor, characters);
        _battleMenuManager.OnAbilityHighlighted(0);

        var targets = _battleMenuManager.TargetSelectElements.CurrentValue;
        Assert.AreEqual(1, targets.Count, "生存している敵は1体のみのため(死亡している敵や味方が混ざっていると失敗する)");
        Assert.AreSame(aliveEnemy, targets[0].Target);
    }

    // SingleAlly指定のアビリティをハイライトすると、対象候補は生存している自チームのみになる(敵・戦闘不能を除外)
    [Test]
    public void OnAbilityHighlighted_SingleAlly_TargetsAliveAlliesOnly()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var aliveAlly = CreateCharacter("ally_alive", CharacterTeam.Player);
        var deadAlly = CreateCharacter("ally_dead", CharacterTeam.Player, isAlive: false);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        var characters = new List<CharacterStatus> { actor, aliveAlly, deadAlly, enemy };

        _battleMenuManager.StartSelection(actor, characters);
        _battleMenuManager.OnAbilityHighlighted(0);

        var targets = _battleMenuManager.TargetSelectElements.CurrentValue.Select(e => e.Target).ToList();
        Assert.AreEqual(2, targets.Count, "生存している味方(actor自身含む)は2体のため(死亡している味方や敵が混ざっていると失敗する)");
        CollectionAssert.Contains(targets, actor);
        CollectionAssert.Contains(targets, aliveAlly);
    }

    // All指定(敵全体攻撃)でも、将来の追加効果(吹き飛ばし等)のため対象候補は生存している敵チームになる(空にはならない)
    [Test]
    public void OnAbilityHighlighted_All_TargetsAliveEnemiesOnly()
    {
        var all = CreateAbility(AbilityTarget.All);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var aliveEnemy = CreateCharacter("enemy_alive", CharacterTeam.Enemy);
        var deadEnemy = CreateCharacter("enemy_dead", CharacterTeam.Enemy, isAlive: false);
        actor.Abilities = new List<AbilityDataAsset> { all };

        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, aliveEnemy, deadEnemy });

        var targets = _battleMenuManager.TargetSelectElements.CurrentValue;
        Assert.AreEqual(1, targets.Count, "生存している敵は1体のみのため(死亡している敵が混ざっていると失敗する)");
        Assert.AreSame(aliveEnemy, targets[0].Target);
    }

    // AllAlly指定(自チーム全体強化等)でも、将来の追加効果のため対象候補は生存している自チームになる(空にはならない)
    [Test]
    public void OnAbilityHighlighted_AllAlly_TargetsAliveAlliesOnly()
    {
        var allAlly = CreateAbility(AbilityTarget.AllAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var deadAlly = CreateCharacter("ally_dead", CharacterTeam.Player, isAlive: false);
        actor.Abilities = new List<AbilityDataAsset> { allAlly };

        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, deadAlly });

        var targets = _battleMenuManager.TargetSelectElements.CurrentValue;
        Assert.AreEqual(1, targets.Count, "生存している味方(actor自身)は1体のみのため(死亡している味方が混ざっていると失敗する)");
        Assert.AreSame(actor, targets[0].Target);
    }

    // Single指定で有効な対象indexを渡すとOnSelectionConfirmedがAbility+Target付きで発火する
    [Test]
    public void Confirm_Single_WithValidTarget_FiresOnSelectionConfirmed()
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
        Assert.AreSame(enemy, confirmed.Value.Target);
    }

    // SingleAlly指定で有効な対象indexを渡すとOnSelectionConfirmedがAbility+Target付きで発火する
    [Test]
    public void Confirm_SingleAlly_WithValidTarget_FiresOnSelectionConfirmed()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var ally = CreateCharacter("ally", CharacterTeam.Player);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, ally });

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 1);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(singleAlly, confirmed.Value.Ability);
        Assert.AreSame(ally, confirmed.Value.Target);
    }

    // All指定でも有効な対象indexを渡すとOnSelectionConfirmedがAbility+Target付きで発火する(対象範囲によらず単体ターゲットを持つ)
    [Test]
    public void Confirm_All_WithValidTarget_FiresOnSelectionConfirmed()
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
        Assert.AreSame(enemy, confirmed.Value.Target);
    }

    // AllAlly指定でも有効な対象indexを渡すとOnSelectionConfirmedがAbility+Target付きで発火する(対象範囲によらず単体ターゲットを持つ)
    [Test]
    public void Confirm_AllAlly_WithValidTarget_FiresOnSelectionConfirmed()
    {
        var allAlly = CreateAbility(AbilityTarget.AllAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        actor.Abilities = new List<AbilityDataAsset> { allAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor });

        BattleAbilitySelection? confirmed = null;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _battleMenuManager.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(allAlly, confirmed.Value.Ability);
        Assert.AreSame(actor, confirmed.Value.Target);
    }

    // All指定でも、targetIndexが対象候補に存在しない(範囲外)場合はOnSelectionConfirmedが発火しない
    [Test]
    public void Confirm_All_InvalidTargetIndex_DoesNotFireOnSelectionConfirmed()
    {
        var all = CreateAbility(AbilityTarget.All);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        var enemy = CreateCharacter("enemy", CharacterTeam.Enemy);
        actor.Abilities = new List<AbilityDataAsset> { all };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor, enemy });

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 99);

        Assert.IsFalse(fired);
    }

    // abilityIndexが無効(範囲外)な場合はOnSelectionConfirmedが発火しない
    [Test]
    public void Confirm_InvalidAbilityIndex_DoesNotFireOnSelectionConfirmed()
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

    // Confirmは対象範囲(Single/SingleAlly/All/AllAlly)を問わず同じガード(候補リストにtargetIndexが存在するか)を通るため、
    // Single/SingleAlly/Allそれぞれについて「対象候補に存在しないindexを渡すと発火しない」ことを個別に検証する。
    // (対象範囲ごとの分岐が将来復活した際に、いずれかの分岐だけガードが抜けるリグレッションを検出するため)

    // Single指定で対象indexが候補リストに存在しない(範囲外)場合はOnSelectionConfirmedが発火しない
    [Test]
    public void Confirm_Single_InvalidTargetIndex_DoesNotFireOnSelectionConfirmed()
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

    // SingleAlly指定で対象indexが候補リストに存在しない(範囲外)場合はOnSelectionConfirmedが発火しない
    [Test]
    public void Confirm_SingleAlly_InvalidTargetIndex_DoesNotFireOnSelectionConfirmed()
    {
        var singleAlly = CreateAbility(AbilityTarget.SingleAlly);
        var actor = CreateCharacter("actor", CharacterTeam.Player);
        actor.Abilities = new List<AbilityDataAsset> { singleAlly };
        _battleMenuManager.StartSelection(actor, new List<CharacterStatus> { actor });

        bool fired = false;
        using var subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _battleMenuManager.Confirm(0, 99);

        Assert.IsFalse(fired);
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
            status.CurrentHp = 0;
        }
        return status;
    }
}
