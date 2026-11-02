using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// VoltageTieredAbilityDataAsset.ResolveMotionStateName(ボルテージの段階ごとに再生するstate名)を検証する(ticket-362)。
// 段階の選び方はCalculateAttackCountと同じ: ボルテージがMinVoltage以上の段階のうち、配列上で最後のものを使う。
public class VoltageTieredAbilityDataAsset_MotionStateName_Test
{
    const int BaseAttackCount = 1;
    const string BaseStateName = "Nagiharai";

    // 警告の文言は実装側で決めるため、種別(Warning)だけを確認する
    static readonly Regex AnyMessage = new(".*");

    List<Object> _created;
    SpecialParameterDataAsset _voltage;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        _voltage.Name = "ボルテージ";
        _voltage.InitialValue = 1;
        _voltage.MaxValue = 10;
        _created.Add(_voltage);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // 各段階の境界(MinVoltageちょうど・その手前)で、満たす最後の段階のMotionStateNameを返す
    [TestCase(1, "Nagiharai_1")]
    [TestCase(2, "Nagiharai_2")]
    [TestCase(4, "Nagiharai_2")]
    [TestCase(5, "Nagiharai_3")]
    [TestCase(7, "Nagiharai_3")]
    [TestCase(8, "Nagiharai_4")]
    [TestCase(9, "Nagiharai_4")]
    [TestCase(10, "Nagiharai_5")]
    public void ResolveMotionStateName_満たす最後の段階のMotionStateNameを返す(int voltage, string expected)
    {
        var ability = CreateAbility(
            Tier(1, 1, "Nagiharai_1"),
            Tier(2, 2, "Nagiharai_2"),
            Tier(5, 3, "Nagiharai_3"),
            Tier(8, 4, "Nagiharai_4"),
            Tier(10, 5, "Nagiharai_5"));

        Assert.AreEqual(expected, ability.ResolveMotionStateName(ContextWithVoltage(voltage)));
    }

    // ボルテージがどの段階のMinVoltageにも届かなければ、土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_どの段階も満たさないと土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(
            Tier(2, 2, "Nagiharai_2"),
            Tier(5, 3, "Nagiharai_3"));

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithVoltage(1)));
    }

    // どの段階も満たさないときは、警告ログを出さない
    [Test]
    public void ResolveMotionStateName_どの段階も満たさないと警告ログを出さない()
    {
        var ability = CreateAbility(
            Tier(2, 2, "Nagiharai_2"),
            Tier(5, 3, "Nagiharai_3"));

        ability.ResolveMotionStateName(ContextWithVoltage(1));

        LogAssert.NoUnexpectedReceived();
    }

    // Tiersが空なら、土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_Tiersが空なら土台のMotionStateNameを返す()
    {
        var ability = CreateAbility();

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithVoltage(10)));
    }

    // Tiersがnullなら、例外を投げずに土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_Tiersがnullなら土台のMotionStateNameを返す()
    {
        var ability = CreateAbility();
        ability.Tiers = null;

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithVoltage(10)));
    }

    // Tiersがnullのときは、警告ログを出さない
    [Test]
    public void ResolveMotionStateName_Tiersがnullだと警告ログを出さない()
    {
        var ability = CreateAbility();
        ability.Tiers = null;

        ability.ResolveMotionStateName(ContextWithVoltage(10));

        LogAssert.NoUnexpectedReceived();
    }

    // 選ばれた段階のMotionStateNameが空文字なら、土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_選ばれた段階のMotionStateNameが空文字なら土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(Tier(1, 3, ""));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithVoltage(1)));
    }

    // 選ばれた段階のMotionStateNameが空文字のとき、想定外の設定として警告ログが出る
    [Test]
    public void ResolveMotionStateName_選ばれた段階のMotionStateNameが空文字だと警告ログを出す()
    {
        var ability = CreateAbility(Tier(1, 3, ""));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.ResolveMotionStateName(ContextWithVoltage(1));
    }

    // 選ばれた段階のMotionStateNameがnullなら、空文字と同様に土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_選ばれた段階のMotionStateNameがnullなら土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(Tier(1, 3, null));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithVoltage(1)));
    }

    // 選ばれた段階のMotionStateNameがnullのとき、想定外の設定として警告ログが出る
    [Test]
    public void ResolveMotionStateName_選ばれた段階のMotionStateNameがnullだと警告ログを出す()
    {
        var ability = CreateAbility(Tier(1, 3, null));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.ResolveMotionStateName(ContextWithVoltage(1));
    }

    // 選ばれた段階のMotionStateNameが空のとき、手前の段階のMotionStateNameへはフォールバックせず土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_選ばれた段階が空なら手前の段階ではなく土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(
            Tier(1, 2, "Nagiharai_2"),
            Tier(5, 3, ""));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithVoltage(5)));
    }

    // Tiersが昇順に並んでいなくても、満たす段階のうち配列上で最後のもののMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_昇順でないTiersでも配列上で最後に満たす段階のMotionStateNameを返す()
    {
        var ability = CreateAbility(
            Tier(1, 1, "A"),
            Tier(5, 3, "B"),
            Tier(2, 2, "C"));

        Assert.AreEqual("C", ability.ResolveMotionStateName(ContextWithVoltage(6)));
    }

    // 判定に使うボルテージは、アビリティに設定されたVoltageの値である(別の特殊パラメータの値では判定しない)
    [Test]
    public void ResolveMotionStateName_設定されたVoltageの値で判定する()
    {
        var other = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        other.Name = "別のパラメータ";
        _created.Add(other);
        var ability = CreateAbility(
            Tier(1, 1, "Nagiharai_1"),
            Tier(5, 3, "Nagiharai_3"));
        var context = new FakeAbilityContext(new Dictionary<SpecialParameterDataAsset, int>
        {
            { _voltage, 1 },
            { other, 10 },
        });

        Assert.AreEqual("Nagiharai_1", ability.ResolveMotionStateName(context));
    }

    // MotionStateNameを設定しても、攻撃回数は満たす最後の段階のAttackCountのまま(CalculateAttackCountの挙動は変わらない)
    [Test]
    public void CalculateAttackCount_MotionStateNameを設定しても満たす最後の段階の攻撃回数を返す()
    {
        var ability = CreateAbility(
            Tier(1, 1, "Nagiharai_1"),
            Tier(5, 3, "Nagiharai_3"));

        Assert.AreEqual(3, ability.CalculateAttackCount(ContextWithVoltage(5)));
    }

    // 選ばれた段階のMotionStateNameが空でも、攻撃回数はその段階の値のまま(ステート名のフォールバックは攻撃回数に波及しない)
    [Test]
    public void CalculateAttackCount_選ばれた段階のMotionStateNameが空でも段階の攻撃回数を返す()
    {
        var ability = CreateAbility(Tier(1, 3, ""));

        Assert.AreEqual(3, ability.CalculateAttackCount(ContextWithVoltage(1)));
    }

    // どの段階も満たさないとき、攻撃回数は土台のAttackCountのまま(CalculateAttackCountの挙動は変わらない)
    [Test]
    public void CalculateAttackCount_どの段階も満たさないと土台のAttackCountを返す()
    {
        var ability = CreateAbility(Tier(5, 3, "Nagiharai_3"));

        Assert.AreEqual(BaseAttackCount, ability.CalculateAttackCount(ContextWithVoltage(1)));
    }

    // MotionStateNameを設定しても、表示名は選ばれた段階のEnhancedNameのまま(ResolveEnhancedNameの挙動は変わらない)
    [Test]
    public void ResolveEnhancedName_MotionStateNameを設定しても選ばれた段階のEnhancedNameを返す()
    {
        var ability = CreateAbility(
            Tier(1, 1, "Nagiharai_1", ""),
            Tier(5, 3, "Nagiharai_3", "薙ぎ払い++"));

        Assert.AreEqual("薙ぎ払い++", ability.ResolveEnhancedName(ContextWithVoltage(5)));
    }

    // MotionStateNameだけを設定してEnhancedNameが空の段階では、表示名はnull(変化なし)のまま
    [Test]
    public void ResolveEnhancedName_MotionStateNameだけ設定した段階ではnullを返す()
    {
        var ability = CreateAbility(Tier(1, 1, "Nagiharai_1", ""));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithVoltage(1)));
    }

    VoltageTieredAbilityDataAsset CreateAbility(params VoltageTieredAbilityDataAsset.Tier[] tiers)
    {
        var ability = ScriptableObject.CreateInstance<VoltageTieredAbilityDataAsset>();
        ability.Name = "薙ぎ払い";
        ability.AttackCount = BaseAttackCount;
        ability.MotionStateName = BaseStateName;
        ability.Voltage = _voltage;
        ability.Tiers = tiers;
        _created.Add(ability);
        return ability;
    }

    static VoltageTieredAbilityDataAsset.Tier Tier(int minVoltage, int attackCount, string motionStateName, string enhancedName = null) =>
        new VoltageTieredAbilityDataAsset.Tier
        {
            MinVoltage = minVoltage,
            AttackCount = attackCount,
            MotionStateName = motionStateName,
            EnhancedName = enhancedName,
        };

    FakeAbilityContext ContextWithVoltage(int voltage) =>
        new FakeAbilityContext(new Dictionary<SpecialParameterDataAsset, int> { { _voltage, voltage } });

    class FakeAbilityContext : IAbilityContext
    {
        readonly Dictionary<SpecialParameterDataAsset, int> _values;

        public FakeAbilityContext(Dictionary<SpecialParameterDataAsset, int> values)
        {
            _values = values;
        }

        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies => null;
        public IReadOnlyList<ICharacterBuffState> Enemies => null;

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
            parameter != null && _values.TryGetValue(parameter, out var value) ? value : 0;

        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
