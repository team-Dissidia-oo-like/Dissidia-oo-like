using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// 追撃するか(HasFollowUp)を、使用者の状態から決める仮想メソッドの検証(ticket-387)。
// 根拠: Spec-Documents システム/アビリティ実行.md「バフによる追撃（もう一度発動）」・登場クラス表(AbilityDataAsset・FollowUpAbilityDataAsset)、
//       設計判断/アビリティ実行.md D-256(FollowUpAbilityDataAsset は RequiredBuff を1つ持つ)・D-257(AbilityDataAsset.HasFollowUp(context)。既定false)
//   - AbilityDataAsset.HasFollowUp は既定でfalse
//   - FollowUpAbilityDataAsset は、使用者が RequiredBuff をまとっていれば HasFollowUp がtrue
//   - 攻撃回数・ステート名・表示名は変えない
// 設計書から決めきれず、こう仮定した点:
// - HasFollowUp は public で、引数は IAbilityContext(他の仮想メソッド CalculateAttackCount などと同じ)。ここでは本物の AbilityContext を渡す
// - RequiredBuff は BuffDataAsset 型の public フィールド(BuffConditionalAbilityDataAsset.BuffCondition.RequiredBuff と同じ形)
// 使用者・対象は ReductionBattleFixture が作る本物の CharacterStatus(実在し生きている)。
public class FollowUpAbilityDataAsset_Test
{
    const int BaseAttackCount = 3;
    const string BaseStateName = "AquaBullet";

    ReductionBattleFixture _f;
    List<Object> _created;
    CharacterStatus _user;
    BuffDataAsset _gunner;
    BuffDataAsset _unrelated;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _created = new List<Object>();
        _user = _f.Players[0];
        _gunner = CreateBuff("天性の銃使い（テスト用）");
        _unrelated = CreateBuff("加速（テスト用）");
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
        _f.Dispose();
    }

    // ---- 土台の AbilityDataAsset ----

    // 土台の AbilityDataAsset は、使用者がバフを何もまとっていなければ追撃しない(既定false)
    [Test]
    public void HasFollowUp_土台のアビリティはバフが無ければfalse()
    {
        var ability = Track(ScriptableObject.CreateInstance<AbilityDataAsset>());

        Assert.IsFalse(ability.HasFollowUp(Context()));
    }

    // 土台の AbilityDataAsset は、使用者がバフをまとっていても追撃しない(既定false。バフの有無に左右されない)
    [Test]
    public void HasFollowUp_土台のアビリティはバフをまとっていてもfalse()
    {
        var ability = Track(ScriptableObject.CreateInstance<AbilityDataAsset>());
        Give(_user, _gunner);

        Assert.IsFalse(ability.HasFollowUp(Context()));
    }

    // ---- FollowUpAbilityDataAsset ----

    // 使用者が RequiredBuff をまとっていれば追撃する(true)
    [Test]
    public void HasFollowUp_使用者がRequiredBuffをまとっていればtrue()
    {
        var ability = CreateFollowUp(_gunner);
        Give(_user, _gunner);

        Assert.IsTrue(ability.HasFollowUp(Context()));
    }

    // 使用者がバフを何もまとっていなければ追撃しない(false)
    [Test]
    public void HasFollowUp_バフが無ければfalse()
    {
        var ability = CreateFollowUp(_gunner);

        Assert.IsFalse(ability.HasFollowUp(Context()));
    }

    // RequiredBuff と関係ないバフだけをまとっていても追撃しない(false)
    [Test]
    public void HasFollowUp_無関係なバフだけならfalse()
    {
        var ability = CreateFollowUp(_gunner);
        Give(_user, _unrelated);

        Assert.IsFalse(ability.HasFollowUp(Context()));
    }

    // 見るのは使用者のバフだけ: 使用者以外の味方が RequiredBuff をまとっていても、使用者がまとっていなければ追撃しない
    [Test]
    public void HasFollowUp_使用者以外の味方がまとっていてもfalse()
    {
        var ability = CreateFollowUp(_gunner);
        Give(_f.Players[1], _gunner);

        Assert.IsFalse(ability.HasFollowUp(Context()));
    }

    // 追撃しても攻撃回数は変えない: RequiredBuff をまとっていても土台の AttackCount のまま
    [Test]
    public void CalculateAttackCount_RequiredBuffをまとっていても土台のAttackCountのまま()
    {
        var ability = CreateFollowUp(_gunner);
        Give(_user, _gunner);

        Assert.AreEqual(BaseAttackCount, ability.CalculateAttackCount(Context()));
    }

    // 追撃してもステート名は変えない: RequiredBuff をまとっていても土台の MotionStateName のまま
    [Test]
    public void ResolveMotionStateName_RequiredBuffをまとっていても土台のステート名のまま()
    {
        var ability = CreateFollowUp(_gunner);
        Give(_user, _gunner);

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(Context()));
    }

    // 追撃しても表示名は変えない: RequiredBuff をまとっていても変化後の表示名は無い(null。パネルは裏返らない)
    [Test]
    public void ResolveEnhancedName_RequiredBuffをまとっていても変化後の表示名は無い()
    {
        var ability = CreateFollowUp(_gunner);
        Give(_user, _gunner);

        Assert.IsNull(ability.ResolveEnhancedName(Context()));
    }

    // ---- 部品 ----

    AbilityContext Context() => new AbilityContext(_user, _f.Characters, _f.Manager, _f.SpecialParameterManager);

    FollowUpAbilityDataAsset CreateFollowUp(BuffDataAsset requiredBuff)
    {
        var ability = Track(ScriptableObject.CreateInstance<FollowUpAbilityDataAsset>());
        ability.Name = "2-アクアバレット";
        ability.Power = 0f;
        ability.AttackCount = BaseAttackCount;
        ability.MotionStateName = BaseStateName;
        ability.Target = AbilityTarget.Single;
        ability.RequiredBuff = requiredBuff;
        return ability;
    }

    // バフの判定はIdで行われるため、Idを採番したバフを作る(OnValidateはCreateInstanceでは呼ばれない)
    BuffDataAsset CreateBuff(string name)
    {
        var buff = Track(ScriptableObject.CreateInstance<BuffDataAsset>());
        buff.Name = name;
        buff.DurationTurns = 5;
        buff.Frame = EffectFrame.Silver;
        buff.Category = BuffCategory.Other;
        AbilityUseTestFixture.EnsureStatusEffectId(buff);
        return buff;
    }

    void Give(CharacterStatus holder, StatusEffectDataAsset effect)
    {
        _f.AssertParticipants(holder);
        Assert.IsTrue(_f.Manager.TryApply(holder.Id, effect, holder), $"前提: {holder.Name} に {effect.Name} が付かなかった");
    }

    T Track<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
