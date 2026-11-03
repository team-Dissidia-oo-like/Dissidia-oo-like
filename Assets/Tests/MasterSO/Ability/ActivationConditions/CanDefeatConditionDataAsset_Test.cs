using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using static ActivationConditionTestHelper;

// 発動条件「倒せる」(CanDefeatConditionDataAsset)の判定を、設計書(Spec-Documents システム/敵AI/発動条件.md)に沿って検証する。
// 仕様: 1発のダメージ×攻撃回数が、生きている相手の誰か1体の現在HP以上なら成立。1発のダメージは実行時と同じ式・同じ丸め方。
public class CanDefeatConditionDataAsset_Test
{
    readonly List<Object> _created = new();
    CanDefeatConditionDataAsset _condition;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<CanDefeatConditionDataAsset>();
        _created.Add(_condition);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // 相手が複数いる場合、誰か1体でも倒せれば成立する
    [Test]
    public void IsSatisfied_誰か1体でも倒せれば成立する()
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);
        var tough = PlayerWithHp("p0", 100, 100);
        var weak = PlayerWithHp("p1", 100, 10);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), ability, tough, weak)));
    }

    // 全体攻撃のアビリティでも、誰か1体倒せれば成立する
    [Test]
    public void IsSatisfied_全体攻撃でも誰か1体倒せれば成立する()
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);
        ability.Target = AbilityTarget.All;
        var tough = PlayerWithHp("p0", 100, 100);
        var weak = PlayerWithHp("p1", 100, 10);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), ability, tough, weak)));
    }

    // 生きている相手が1人もいなければ成立しない
    [Test]
    public void IsSatisfied_相手がいなければ成立しない()
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), ability)));
    }

    AbilityDataAsset CreateAbility(float power, int attackCount)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Power = power;
        ability.AttackCount = attackCount;
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        return ability;
    }
}
