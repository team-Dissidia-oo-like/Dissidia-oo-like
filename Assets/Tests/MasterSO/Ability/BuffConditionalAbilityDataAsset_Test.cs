using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class BuffConditionalAbilityDataAsset_Test
{
    const int BaseAttackCount = 3;
    const string BaseStateName = "ShippuGiri";

    // 警告の文言は実装側で決めるため、種別(Warning)だけを確認する
    static readonly Regex AnyMessage = new(".*");

    List<Object> _created;
    BuffDataAsset _seiryu;
    BuffDataAsset _nureba;
    BuffDataAsset _unrelated;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _seiryu = CreateBuff("青龍の加護");
        _nureba = CreateBuff("濡烏の加護");
        _unrelated = CreateBuff("加速");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // 必要なバフをまとっていれば、攻撃回数がその組の攻撃回数に切り替わる
    [Test]
    public void CalculateAttackCount_必要なバフをまとっていると組の攻撃回数を返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, "ShippuGiri_Seiryu"));

        Assert.AreEqual(4, ability.CalculateAttackCount(ContextWithBuffs(_seiryu)));
    }

    // 必要なバフをまとっていれば、ステート名がその組のステート名に切り替わる
    [Test]
    public void ResolveMotionStateName_必要なバフをまとっていると組のステート名を返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, "ShippuGiri_Seiryu"));

        Assert.AreEqual("ShippuGiri_Seiryu", ability.ResolveMotionStateName(ContextWithBuffs(_seiryu)));
    }

    // バフを何もまとっていなければ、攻撃回数は土台のAttackCountを返す
    [Test]
    public void CalculateAttackCount_バフが無いと土台のAttackCountを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, "ShippuGiri_Seiryu"));

        Assert.AreEqual(BaseAttackCount, ability.CalculateAttackCount(ContextWithBuffs()));
    }

    // バフを何もまとっていなければ、ステート名は土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_バフが無いと土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, "ShippuGiri_Seiryu"));

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithBuffs()));
    }

    // 組の条件と関係ないバフだけをまとっていても、攻撃回数は土台のAttackCountのまま
    [Test]
    public void CalculateAttackCount_無関係なバフだけだと土台のAttackCountを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, "ShippuGiri_Seiryu"));

        Assert.AreEqual(BaseAttackCount, ability.CalculateAttackCount(ContextWithBuffs(_unrelated)));
    }

    // 組の条件と関係ないバフだけをまとっていても、ステート名は土台のMotionStateNameのまま
    [Test]
    public void ResolveMotionStateName_無関係なバフだけだと土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, "ShippuGiri_Seiryu"));

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithBuffs(_unrelated)));
    }

    // 組が1つも無い場合、バフをまとっていても攻撃回数は土台のAttackCountを返す
    [Test]
    public void CalculateAttackCount_組が空なら土台のAttackCountを返す()
    {
        var ability = CreateAbility();

        Assert.AreEqual(BaseAttackCount, ability.CalculateAttackCount(ContextWithBuffs(_seiryu)));
    }

    // 組が1つも無い場合、バフをまとっていてもステート名は土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_組が空なら土台のMotionStateNameを返す()
    {
        var ability = CreateAbility();

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithBuffs(_seiryu)));
    }

    // 複数の組があるとき、2番目以降の組だけが当てはまる場合はその組の攻撃回数を返す(先頭だけを見ているわけではない)
    [Test]
    public void CalculateAttackCount_2番目の組だけが当てはまるとその組の攻撃回数を返す()
    {
        var ability = CreateAbility(
            Condition(_seiryu, 4, "ShippuGiri_Seiryu"),
            Condition(_nureba, 2, "ShippuGiri_Nureba"));

        Assert.AreEqual(2, ability.CalculateAttackCount(ContextWithBuffs(_nureba)));
    }

    // 複数の組があるとき、2番目以降の組だけが当てはまる場合はその組のステート名を返す
    [Test]
    public void ResolveMotionStateName_2番目の組だけが当てはまるとその組のステート名を返す()
    {
        var ability = CreateAbility(
            Condition(_seiryu, 4, "ShippuGiri_Seiryu"),
            Condition(_nureba, 2, "ShippuGiri_Nureba"));

        Assert.AreEqual("ShippuGiri_Nureba", ability.ResolveMotionStateName(ContextWithBuffs(_nureba)));
    }

    // 複数の組が同時に当てはまるとき、先頭の組の攻撃回数が使われる(後ろの組で上書きされない)
    [Test]
    public void CalculateAttackCount_複数の組が当てはまると先頭の組の攻撃回数を返す()
    {
        var ability = CreateAbility(
            Condition(_seiryu, 4, "ShippuGiri_Seiryu"),
            Condition(_nureba, 2, "ShippuGiri_Nureba"));

        Assert.AreEqual(4, ability.CalculateAttackCount(ContextWithBuffs(_nureba, _seiryu)));
    }

    // 複数の組が同時に当てはまるとき、先頭の組のステート名が使われる
    [Test]
    public void ResolveMotionStateName_複数の組が当てはまると先頭の組のステート名を返す()
    {
        var ability = CreateAbility(
            Condition(_seiryu, 4, "ShippuGiri_Seiryu"),
            Condition(_nureba, 2, "ShippuGiri_Nureba"));

        Assert.AreEqual("ShippuGiri_Seiryu", ability.ResolveMotionStateName(ContextWithBuffs(_nureba, _seiryu)));
    }

    // 当てはまった組のステート名が空文字なら、ステート名は土台のMotionStateNameを使う
    [Test]
    public void ResolveMotionStateName_組のステート名が空なら土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, ""));

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithBuffs(_seiryu)));
    }

    // 当てはまった組のステート名が空でも、攻撃回数はその組の値に切り替わる(ステート名のフォールバックは攻撃回数に波及しない)
    [Test]
    public void CalculateAttackCount_組のステート名が空でも攻撃回数は組の値を返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, ""));

        Assert.AreEqual(4, ability.CalculateAttackCount(ContextWithBuffs(_seiryu)));
    }

    // 当てはまった組のステート名が空文字のとき、想定外の設定として警告ログが出る
    [Test]
    public void ResolveMotionStateName_組のステート名が空文字だと警告ログを出す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, ""));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.ResolveMotionStateName(ContextWithBuffs(_seiryu));
    }

    // 当てはまった組のステート名がnullなら、空文字と同様に土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_組のステート名がnullなら土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, null));

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithBuffs(_seiryu)));
    }

    // 当てはまった組のステート名がnullのとき、想定外の設定として警告ログが出る
    [Test]
    public void ResolveMotionStateName_組のステート名がnullだと警告ログを出す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, null));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.ResolveMotionStateName(ContextWithBuffs(_seiryu));
    }

    // Conditionsがnullなら空として扱い、バフをまとっていても攻撃回数は土台のAttackCountを返す
    [Test]
    public void CalculateAttackCount_Conditionsがnullなら土台のAttackCountを返す()
    {
        var ability = CreateAbility();
        ability.Conditions = null;

        Assert.AreEqual(BaseAttackCount, ability.CalculateAttackCount(ContextWithBuffs(_seiryu)));
    }

    // Conditionsがnullなら空として扱い、バフをまとっていてもステート名は土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_Conditionsがnullなら土台のMotionStateNameを返す()
    {
        var ability = CreateAbility();
        ability.Conditions = null;

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithBuffs(_seiryu)));
    }

    // Conditionsがnullのとき、CalculateAttackCountで想定外の設定として警告ログが出る
    [Test]
    public void CalculateAttackCount_Conditionsがnullだと警告ログを出す()
    {
        var ability = CreateAbility();
        ability.Conditions = null;
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.CalculateAttackCount(ContextWithBuffs(_seiryu));
    }

    // Conditionsがnullのとき、ResolveMotionStateNameで想定外の設定として警告ログが出る
    [Test]
    public void ResolveMotionStateName_Conditionsがnullだと警告ログを出す()
    {
        var ability = CreateAbility();
        ability.Conditions = null;
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.ResolveMotionStateName(ContextWithBuffs(_seiryu));
    }

    // RequiredBuffがnullの組は当てはまらない扱いで無視され、後ろの当てはまる組の攻撃回数が使われる
    [Test]
    public void CalculateAttackCount_RequiredBuffがnullの組は無視され後ろの組の攻撃回数を返す()
    {
        var ability = CreateAbility(
            Condition(null, 9, "Ignored"),
            Condition(_seiryu, 4, "ShippuGiri_Seiryu"));

        Assert.AreEqual(4, ability.CalculateAttackCount(ContextWithBuffs(_seiryu)));
    }

    // RequiredBuffがnullの組は当てはまらない扱いで無視され、後ろの当てはまる組のステート名が使われる
    [Test]
    public void ResolveMotionStateName_RequiredBuffがnullの組は無視され後ろの組のステート名を返す()
    {
        var ability = CreateAbility(
            Condition(null, 9, "Ignored"),
            Condition(_seiryu, 4, "ShippuGiri_Seiryu"));

        Assert.AreEqual("ShippuGiri_Seiryu", ability.ResolveMotionStateName(ContextWithBuffs(_seiryu)));
    }

    // RequiredBuffがnullの組しか無いとき、(バフが1つも無くても)当てはまる扱いにならず土台のAttackCountを返す
    [Test]
    public void CalculateAttackCount_RequiredBuffがnullの組しか無いと土台のAttackCountを返す()
    {
        var ability = CreateAbility(Condition(null, 9, "Ignored"));

        Assert.AreEqual(BaseAttackCount, ability.CalculateAttackCount(ContextWithBuffs()));
    }

    // RequiredBuffがnullの組しか無いとき、当てはまる扱いにならず土台のMotionStateNameを返す
    [Test]
    public void ResolveMotionStateName_RequiredBuffがnullの組しか無いと土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(Condition(null, 9, "Ignored"));

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(ContextWithBuffs()));
    }

    // RequiredBuffがnullの組があるとき、CalculateAttackCountで想定外の設定として警告ログが出る
    [Test]
    public void CalculateAttackCount_RequiredBuffがnullの組があると警告ログを出す()
    {
        var ability = CreateAbility(Condition(null, 9, "Ignored"));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.CalculateAttackCount(ContextWithBuffs());
    }

    // RequiredBuffがnullの組があるとき、ResolveMotionStateNameで想定外の設定として警告ログが出る
    [Test]
    public void ResolveMotionStateName_RequiredBuffがnullの組があると警告ログを出す()
    {
        var ability = CreateAbility(Condition(null, 9, "Ignored"));
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.ResolveMotionStateName(ContextWithBuffs());
    }

    // 判定対象は使用者自身(Self)のバフであり、味方・敵がそのバフをまとっていても切り替わらない
    [Test]
    public void CalculateAttackCount_味方や敵だけがバフをまとっていても土台のAttackCountを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, "ShippuGiri_Seiryu"));
        var context = new FakeAbilityContext(
            self: new FakeBuffState(),
            allies: new[] { new FakeBuffState(_seiryu) },
            enemies: new[] { new FakeBuffState(_seiryu) });

        Assert.AreEqual(BaseAttackCount, ability.CalculateAttackCount(context));
    }

    // 判定対象は使用者自身(Self)のバフであり、味方・敵がそのバフをまとっていてもステート名は切り替わらない
    [Test]
    public void ResolveMotionStateName_味方や敵だけがバフをまとっていても土台のMotionStateNameを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, 4, "ShippuGiri_Seiryu"));
        var context = new FakeAbilityContext(
            self: new FakeBuffState(),
            allies: new[] { new FakeBuffState(_seiryu) },
            enemies: new[] { new FakeBuffState(_seiryu) });

        Assert.AreEqual(BaseStateName, ability.ResolveMotionStateName(context));
    }

    BuffConditionalAbilityDataAsset CreateAbility(params BuffConditionalAbilityDataAsset.BuffCondition[] conditions)
    {
        var ability = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ability.AttackCount = BaseAttackCount;
        ability.MotionStateName = BaseStateName;
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>(conditions);
        _created.Add(ability);
        return ability;
    }

    static BuffConditionalAbilityDataAsset.BuffCondition Condition(BuffDataAsset requiredBuff, int attackCount, string motionStateName) =>
        new BuffConditionalAbilityDataAsset.BuffCondition
        {
            RequiredBuff = requiredBuff,
            AttackCount = attackCount,
            MotionStateName = motionStateName,
        };

    BuffDataAsset CreateBuff(string name)
    {
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = name;
        // OnValidateはCreateInstanceでは自動実行されずIdが空のままになる。
        // Idが全部空だと「どのバフでもHasBuffが一致する」状態になりテストが無意味になるため、明示的に採番する
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(buff, null);
        _created.Add(buff);
        return buff;
    }

    static FakeAbilityContext ContextWithBuffs(params BuffDataAsset[] selfBuffs) =>
        new FakeAbilityContext(new FakeBuffState(selfBuffs), new FakeBuffState[0], new FakeBuffState[0]);

    class FakeBuffState : ICharacterBuffState
    {
        readonly HashSet<string> _buffIds = new();

        public FakeBuffState(params BuffDataAsset[] buffs)
        {
            foreach (var buff in buffs)
            {
                _buffIds.Add(buff.Id);
            }
        }

        public bool HasBuff(string buffId) => _buffIds.Contains(buffId);
        public bool HasDebuff(string debuffId) => false;
        public int BuffCount => _buffIds.Count;
        public int DebuffCount => 0;
        public int CountBuffsByCategory(BuffCategory category) => 0;
        public int CountDebuffsByCategory(DebuffCategory category) => 0;
    }

    class FakeAbilityContext : IAbilityContext
    {
        public FakeAbilityContext(ICharacterBuffState self, IReadOnlyList<ICharacterBuffState> allies, IReadOnlyList<ICharacterBuffState> enemies)
        {
            Self = self;
            Allies = allies;
            Enemies = enemies;
        }

        public ICharacterBuffState Self { get; }
        public IReadOnlyList<ICharacterBuffState> Allies { get; }
        public IReadOnlyList<ICharacterBuffState> Enemies { get; }

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
