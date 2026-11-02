using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using static ActivationConditionTestHelper;

// 発動条件「倒せる」(CanDefeatConditionDataAsset)の判定を、設計書(Spec-Documents システム/敵AI/発動条件.md)に沿って検証する。
// 仕様: 1発のダメージ×攻撃回数が、生きている相手の誰か1体の現在HP以上なら成立。1発のダメージは実行時と同じ式・同じ丸め方。
// ダメージ式(システム/アビリティ実行.md): max(0, (Power + 使用者Attack - 対象Defense) × (1 - 属性耐性) × (1 - 攻撃属性耐性))、1発ごとにMath.Roundで丸める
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

    // 合計ダメージが相手の現在HPとちょうど同じなら倒せる(境界: 以上なので成立)
    [Test]
    public void IsSatisfied_合計ダメージが現在HPちょうどなら成立する()
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);
        var target = PlayerWithHp("p0", 100, 10);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), ability, target)));
    }

    // 判定時点の攻撃力(バフ・デバフで変わった後の値)がそのまま使われる
    [Test]
    public void IsSatisfied_判定時点で変化した攻撃力が反映される()
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);
        var actor = Enemy(attack: 0f);
        actor.Attack = 5f;
        var target = PlayerWithHp("p0", 100, 15);

        Assert.IsTrue(_condition.IsSatisfied(Context(actor, ability, target)));
    }

    // 1発ごとに実行時と同じく丸めてから攻撃回数を掛ける: 10.6は11に丸まり×2=22なので、現在HP22を倒せる(丸めずに掛けると21.2で倒せない)
    [Test]
    public void IsSatisfied_1発ごとに丸めてから攻撃回数を掛ける_切り上がる場合()
    {
        var ability = CreateAbility(power: 10.6f, attackCount: 2);
        var target = PlayerWithHp("p0", 100, 22);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), ability, target)));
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
