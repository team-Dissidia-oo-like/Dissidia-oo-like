using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// AbilityDataAsset.ResolveEnhancedNameの既定動作(変化の仕組みを持たないアビリティは常に「変化なし」=null)を検証する(ticket-265)。
public class AbilityDataAsset_ResolveEnhancedName_Test
{
    AbilityDataAsset _ability;

    [SetUp]
    public void SetUp()
    {
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        _ability.Name = "斬撃";
        _ability.AttackCount = 1;
        _ability.MotionStateName = "Slash";
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_ability);
    }

    // 変化の仕組みを持たない土台のアビリティは、contextを渡してもnull(変化なし)を返す
    [Test]
    public void ResolveEnhancedName_土台のアビリティはnullを返す()
    {
        Assert.IsNull(_ability.ResolveEnhancedName(new FakeAbilityContext()));
    }

    // 土台のアビリティは、使用者の状態(バフやボルテージ)がどうであってもnullを返す(contextの中身を見ない)
    [Test]
    public void ResolveEnhancedName_使用者がバフやボルテージを持っていても土台のアビリティはnullを返す()
    {
        var context = new FakeAbilityContext(hasAnyBuff: true, specialParameterValue: 10);

        Assert.IsNull(_ability.ResolveEnhancedName(context));
    }

    // 土台のアビリティは、Nameが設定されていてもそれを変化後の名前として返さない(変化なしはnullで表す)
    [Test]
    public void ResolveEnhancedName_土台のアビリティはNameを返さない()
    {
        Assert.AreNotEqual(_ability.Name, _ability.ResolveEnhancedName(new FakeAbilityContext()));
    }

    // ResolveEnhancedNameは派生クラスで上書きできる仮想メソッドである
    [Test]
    public void ResolveEnhancedName_仮想メソッドである()
    {
        var method = typeof(AbilityDataAsset).GetMethod(nameof(AbilityDataAsset.ResolveEnhancedName), new[] { typeof(IAbilityContext) });

        Assert.IsNotNull(method);
        Assert.IsTrue(method.IsVirtual && !method.IsFinal);
    }

    class FakeBuffState : ICharacterBuffState
    {
        readonly bool _hasAnyBuff;

        public FakeBuffState(bool hasAnyBuff)
        {
            _hasAnyBuff = hasAnyBuff;
        }

        public bool HasBuff(string buffId) => _hasAnyBuff;
        public bool HasDebuff(string debuffId) => false;
        public int BuffCount => _hasAnyBuff ? 1 : 0;
        public int DebuffCount => 0;
        public int CountBuffsByCategory(BuffCategory category) => 0;
        public int CountDebuffsByCategory(DebuffCategory category) => 0;
    }

    class FakeAbilityContext : IAbilityContext
    {
        readonly int _specialParameterValue;

        public FakeAbilityContext(bool hasAnyBuff = false, int specialParameterValue = 0)
        {
            Self = new FakeBuffState(hasAnyBuff);
            _specialParameterValue = specialParameterValue;
        }

        public ICharacterBuffState Self { get; }
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => _specialParameterValue;
        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
