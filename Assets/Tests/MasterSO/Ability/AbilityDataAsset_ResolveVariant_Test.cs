using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// AbilityDataAsset.ResolveVariantの既定動作(使用者の状態で実際に使うアビリティ。既定は自分自身)を検証する(ticket-265)。
public class AbilityDataAsset_ResolveVariant_Test
{
    List<Object> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // すり替わりの仕組みを持たない土台のアビリティは、自分自身を返す
    [Test]
    public void ResolveVariant_土台のアビリティは自分自身を返す()
    {
        var ability = Create<AbilityDataAsset>();

        Assert.AreSame(ability, ability.ResolveVariant(new FakeAbilityContext()));
    }

    // 土台のアビリティは、使用者がバフやボルテージを持っていても自分自身を返す(contextの中身を見ない)
    [Test]
    public void ResolveVariant_使用者がバフやボルテージを持っていても土台のアビリティは自分自身を返す()
    {
        var ability = Create<AbilityDataAsset>();

        Assert.AreSame(ability, ability.ResolveVariant(new FakeAbilityContext(hasAnyBuff: true, specialParameterValue: 10)));
    }

    // ResolveVariantを上書きしていない派生(加護で攻撃回数が変わるアビリティ)も、加護中に自分自身を返す
    [Test]
    public void ResolveVariant_上書きしていない派生は加護中でも自分自身を返す()
    {
        var ability = Create<BuffConditionalAbilityDataAsset>();

        Assert.AreSame(ability, ability.ResolveVariant(new FakeAbilityContext(hasAnyBuff: true)));
    }

    // ResolveVariantは派生クラスで上書きできる仮想メソッドである
    [Test]
    public void ResolveVariant_仮想メソッドである()
    {
        var method = typeof(AbilityDataAsset).GetMethod(nameof(AbilityDataAsset.ResolveVariant), new[] { typeof(IAbilityContext) });

        Assert.IsNotNull(method);
        Assert.IsTrue(method.IsVirtual && !method.IsFinal);
    }

    // ResolveVariantの戻り値の型はAbilityDataAssetである
    [Test]
    public void ResolveVariant_戻り値の型はAbilityDataAssetである()
    {
        var method = typeof(AbilityDataAsset).GetMethod(nameof(AbilityDataAsset.ResolveVariant), new[] { typeof(IAbilityContext) });

        Assert.AreEqual(typeof(AbilityDataAsset), method.ReturnType);
    }

    T Create<T>() where T : AbilityDataAsset
    {
        var ability = ScriptableObject.CreateInstance<T>();
        ability.Name = "斬撃";
        ability.AttackCount = 1;
        ability.MotionStateName = "Slash";
        _created.Add(ability);
        return ability;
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
