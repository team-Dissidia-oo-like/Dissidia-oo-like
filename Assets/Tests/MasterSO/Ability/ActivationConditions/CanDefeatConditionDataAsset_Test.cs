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

    // 合計ダメージが相手の現在HPに1足りなければ倒せない(境界)
    [Test]
    public void IsSatisfied_合計ダメージが現在HPに1足りなければ成立しない()
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);
        var target = PlayerWithHp("p0", 100, 11);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), ability, target)));
    }

    // 1発のダメージ×攻撃回数で判定する(10×3=30で、現在HP30は倒せる・31は倒せない)
    [TestCase(30, true)]
    [TestCase(31, false)]
    public void IsSatisfied_1発のダメージに攻撃回数を掛けて判定する(int currentHp, bool expected)
    {
        var ability = CreateAbility(power: 10f, attackCount: 3);
        var target = PlayerWithHp("p0", 100, currentHp);

        Assert.AreEqual(expected, _condition.IsSatisfied(Context(Enemy(), ability, target)));
    }

    // 使用者の攻撃力が1発のダメージに加算される(Power10+Attack5=15で、現在HP15は倒せる・16は倒せない)
    [TestCase(15, true)]
    [TestCase(16, false)]
    public void IsSatisfied_使用者の攻撃力が反映される(int currentHp, bool expected)
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);
        var target = PlayerWithHp("p0", 100, currentHp);

        Assert.AreEqual(expected, _condition.IsSatisfied(Context(Enemy(attack: 5f), ability, target)));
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

    // 対象の防御力が1発のダメージから差し引かれる(Power10-Defense5=5で、現在HP5は倒せる・6は倒せない)
    [TestCase(5, true)]
    [TestCase(6, false)]
    public void IsSatisfied_対象の防御力が反映される(int currentHp, bool expected)
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);
        var target = Player("p0", defense: 5f);
        target.SetCurrentHp(currentHp);

        Assert.AreEqual(expected, _condition.IsSatisfied(Context(Enemy(), ability, target)));
    }

    // 対象の属性耐性が割合として掛かる(Power20×(1-0.5)=10で、現在HP10は倒せる・11は倒せない)
    [TestCase(10, true)]
    [TestCase(11, false)]
    public void IsSatisfied_対象の属性耐性が反映される(int currentHp, bool expected)
    {
        var ability = CreateAbility(power: 20f, attackCount: 1);
        ability.Attribute = AttributeType.Fire;
        var target = PlayerWithResistance("p0", AttributeType.Fire, 0.5f);
        target.SetCurrentHp(currentHp);

        Assert.AreEqual(expected, _condition.IsSatisfied(Context(Enemy(), ability, target)));
    }

    // 1発ごとに実行時と同じく丸めてから攻撃回数を掛ける: 10.6は11に丸まり×2=22なので、現在HP22を倒せる(丸めずに掛けると21.2で倒せない)
    [Test]
    public void IsSatisfied_1発ごとに丸めてから攻撃回数を掛ける_切り上がる場合()
    {
        var ability = CreateAbility(power: 10.6f, attackCount: 2);
        var target = PlayerWithHp("p0", 100, 22);

        Assert.IsTrue(_condition.IsSatisfied(Context(Enemy(), ability, target)));
    }

    // 1発ごとに実行時と同じく丸めてから攻撃回数を掛ける: 10.4は10に丸まり×3=30なので、現在HP31は倒せない(丸めずに掛けると31.2で倒せてしまう)
    [Test]
    public void IsSatisfied_1発ごとに丸めてから攻撃回数を掛ける_切り捨てられる場合()
    {
        var ability = CreateAbility(power: 10.4f, attackCount: 3);
        var target = PlayerWithHp("p0", 100, 31);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), ability, target)));
    }

    // 防御力が威力を上回りダメージが0になる場合は、現在HPが1でも倒せない
    [Test]
    public void IsSatisfied_ダメージが0なら倒せない()
    {
        var ability = CreateAbility(power: 10f, attackCount: 3);
        var target = Player("p0", defense: 100f);
        target.SetCurrentHp(1);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), ability, target)));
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

    // 相手が複数いても、誰も倒せなければ成立しない
    [Test]
    public void IsSatisfied_誰も倒せなければ成立しない()
    {
        var ability = CreateAbility(power: 10f, attackCount: 1);
        var a = PlayerWithHp("p0", 100, 11);
        var b = PlayerWithHp("p1", 100, 50);

        Assert.IsFalse(_condition.IsSatisfied(Context(Enemy(), ability, a, b)));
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
