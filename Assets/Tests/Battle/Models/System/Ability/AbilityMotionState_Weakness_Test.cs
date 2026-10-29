using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// 弱点を突いたかの記録: AbilityMotionState.NotifyHit が弱点の印の付いたヒットを見て HasHitWeakness を立て、次の RequestMotion で下ろすことの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/アビリティ実行.md「属性弱点」・全体の流れ・「気をつける点」(HasHitWeakness は最後に出した要求のぶんだけ。
//       RequestMotion のたびに下ろされる。トラップの要求も同じ窓口を通る)、設計判断/アビリティ実行.md D-225
// 設計書から決めきれず、こう仮定した点:
// - HasHitWeakness は AbilityMotionState の public な bool を返すプロパティ
// - NotifyMotionFinished では下ろさない(BattleLoop が「自分の技のモーション終了直後」に読むため。設計書の「次の RequestMotion で下ろす」から)
// 印は AbilityExecutor の実際の出力(AbilityExecutor_Weakness_Test で検証)を使い、手で作った内訳は使わない
public class AbilityMotionState_Weakness_Test
{
    ReductionBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _user;
    CharacterStatus _t0;
    CharacterStatus _t1;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 2);
        _state = new AbilityMotionState();
        _user = _f.Players[0];
        _t0 = _f.Enemies[0];
        _t1 = _f.Enemies[1];
        _user.Attack = 20f;
        _f.AssertParticipants(_user, _t0, _t1);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // 何も要求していない初期状態では立っていない
    [Test]
    public void HasHitWeakness_初期状態ではfalse()
    {
        Assert.IsFalse(_state.HasHitWeakness);
    }

    // 弱点の印の付いたヒットを NotifyHit で反映すると立つ
    [Test]
    public void NotifyHit_弱点の印のヒットを反映するとHasHitWeaknessが立つ()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(AbilityTarget.Single), _user, _state, _t0);

        _state.NotifyHit();

        Assert.IsTrue(_state.HasHitWeakness);
    }

    // 要求しただけ(NotifyHit の前)では立たない。立てるのはHPへ反映するヒットの時点
    [Test]
    public void RequestMotion_ヒットを反映する前は弱点でも立たない()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);

        _f.Execute(Attack(AbilityTarget.Single), _user, _state, _t0);

        Assert.IsFalse(_state.HasHitWeakness);
    }

    // 弱点の印が無いヒットを反映しても立たない
    [Test]
    public void NotifyHit_弱点でないヒットではHasHitWeaknessは立たない()
    {
        _f.Execute(Attack(AbilityTarget.Single), _user, _state, _t0);

        _state.NotifyHit();

        Assert.IsFalse(_state.HasHitWeakness);
    }

    // 全体攻撃で1体だけ弱点でも立つ
    [Test]
    public void NotifyHit_全体攻撃で1体だけ弱点でも立つ()
    {
        WeaknessTestHelper.SetResistance(_t1, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(AbilityTarget.All), _user, _state);

        _state.NotifyHit();

        Assert.IsTrue(_state.HasHitWeakness);
    }

    // 多段ヒットでは、最初のヒットを反映した時点で立ち、2発目以降のヒットでも立ったまま
    [Test]
    public void NotifyHit_多段ヒットでは最初のヒットで立ち最後まで立ったまま()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(AbilityTarget.Single, attackCount: 3), _user, _state, _t0);

        _state.NotifyHit();
        Assert.IsTrue(_state.HasHitWeakness, "1ヒット目の後");
        _state.NotifyHit();
        _state.NotifyHit();

        Assert.IsTrue(_state.HasHitWeakness, "全ヒットの後");
    }

    // 立った後に NotifyMotionFinished が来ても、まだ立っている(BattleLoop が終了直後に読む)
    [Test]
    public void NotifyMotionFinished_終了しても立ったまま()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(AbilityTarget.Single), _user, _state, _t0);
        _state.NotifyHit();

        _state.NotifyMotionFinished();

        Assert.IsTrue(_state.HasHitWeakness);
    }

    // 次の RequestMotion(弱点でない技)で下ろされる
    [Test]
    public void RequestMotion_次の要求で下ろされる()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(AbilityTarget.Single), _user, _state, _t0);
        _state.NotifyHit();
        _state.NotifyMotionFinished();
        Assert.IsTrue(_state.HasHitWeakness, "前提: 弱点を突いた直後は立っている");

        _f.Execute(Attack(AbilityTarget.Single, AttributeType.Water), _user, _state, _t0);

        Assert.IsFalse(_state.HasHitWeakness);
    }

    // トラップの要求(同じ窓口を通る)でも下ろされ、トラップのヒットでは立たない(持ち主が弱点でも)
    [Test]
    public void RequestMotion_トラップの要求でも下ろされトラップのヒットでは立たない()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(AbilityTarget.Single), _user, _state, _t0);
        _state.NotifyHit();
        _state.NotifyMotionFinished();
        Assert.IsTrue(_state.HasHitWeakness, "前提: 弱点を突いた直後は立っている");
        var trap = _f.CreateTrap("火のトラップ", TrapScope.Self, basePower: 10f, powerMultiplier: 1f, attribute: AttributeType.Fire);
        Assert.IsTrue(_f.Manager.TryApply(_t0.Id, trap, _user), "前提: 敵にトラップが付く");

        var request = TrapExecutor.CreateRequests(_t0, _f.Characters, _f.Manager).Single();
        _state.RequestMotion(request);
        Assert.IsFalse(_state.HasHitWeakness, "要求を出した時点で下ろされる");
        _state.NotifyHit();

        Assert.IsFalse(_state.HasHitWeakness, "トラップのヒットでは立たない");
    }

    // 技の途中の追加効果で耐性が変わっても、技を選んだ時点の印で立つ(弱点が消える追加効果でも立つ)
    [Test]
    public void NotifyHit_追加効果で弱点でなくなっても選んだ時点の印で立つ()
    {
        WeaknessTestHelper.SetResistance(_t0, AttributeType.Fire, -0.5f);
        var changing = UnityEngine.ScriptableObject.CreateInstance<ResistanceResettingAbilityDataAsset>();
        changing.Power = 20f;
        changing.AttackCount = 1;
        changing.Attribute = AttributeType.Fire;
        changing.Target = AbilityTarget.Single;
        changing.ResistanceOwner = _t0;
        try
        {
            _f.Execute(changing, _user, _state, _t0);

            _state.NotifyHit();
            _state.NotifyAdditionalEffect();
            Assert.AreEqual(0f, _t0.GetAttributeResistance(AttributeType.Fire), "前提: 追加効果で耐性が0に戻っているはず");

            Assert.IsTrue(_state.HasHitWeakness);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(changing);
        }
    }

    // 味方への回復のヒットでは立たない(味方が弱点でも)
    [Test]
    public void NotifyHit_味方への回復では立たない()
    {
        WeaknessTestHelper.SetResistance(_user, AttributeType.Fire, -0.5f);
        var heal = _f.CreateAbility(AbilityTarget.AllAlly, 10f, 1, AttributeType.Fire);
        heal.EffectType = AbilityEffectType.Heal;
        _f.Execute(heal, _user, _state);

        _state.NotifyHit();

        Assert.IsFalse(_state.HasHitWeakness);
    }

    AbilityDataAsset Attack(AbilityTarget target, AttributeType attribute = AttributeType.Fire, int attackCount = 1) =>
        _f.CreateAbility(target, 20f, attackCount, attribute);

    // 追加効果で対象の火耐性を0に戻すテスト用アビリティ
    class ResistanceResettingAbilityDataAsset : AbilityDataAsset
    {
        public CharacterStatus ResistanceOwner;

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            WeaknessTestHelper.SetResistance(ResistanceOwner, AttributeType.Fire, 0f);
        }
    }
}
