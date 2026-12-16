using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// BuffConditionalAbilityDataAsset.ResolveEnhancedName(使用者のバフで変化しているときの表示名)を検証する(ticket-265)。
// 組の探し方はCalculateAttackCountと同じ: Conditionsを先頭から調べ、使用者がRequiredBuffをまとっている最初の組を使う。
// RequiredBuffがnullの組は飛ばし、Conditionsがnullなら組無しとして扱う。
// 設定漏れ時の警告ログの有無は実装方針に記載が無いため、ここでは検証しない(Warningはテストを失敗させない)。
public class BuffConditionalAbilityDataAsset_EnhancedName_Test
{
    const int BaseAttackCount = 3;
    const string BaseStateName = "ShippuGiri";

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

    // 必要なバフをまとっていて、その組にEnhancedNameが設定されていれば、そのEnhancedNameを返す
    [Test]
    public void ResolveEnhancedName_必要なバフをまとっていると組のEnhancedNameを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, "疾風斬り+"));

        Assert.AreEqual("疾風斬り+", ability.ResolveEnhancedName(ContextWithBuffs(_seiryu)));
    }

    // 当てはまる組があっても、その組のEnhancedNameが空文字ならnull(変化なし扱い)を返す
    [Test]
    public void ResolveEnhancedName_当てはまる組のEnhancedNameが空文字ならnullを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, ""));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs(_seiryu)));
    }

    // 当てはまる組があっても、その組のEnhancedNameがnullならnull(変化なし扱い)を返す
    [Test]
    public void ResolveEnhancedName_当てはまる組のEnhancedNameがnullならnullを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, null));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs(_seiryu)));
    }

    // バフを何もまとっていなければ、当てはまる組が無いのでnullを返す
    [Test]
    public void ResolveEnhancedName_バフが無いとnullを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, "疾風斬り+"));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs()));
    }

    // 組の条件と関係ないバフだけをまとっていても、当てはまる組が無いのでnullを返す
    [Test]
    public void ResolveEnhancedName_無関係なバフだけだとnullを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, "疾風斬り+"));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs(_unrelated)));
    }

    // 組が1つも無ければ、バフをまとっていてもnullを返す
    [Test]
    public void ResolveEnhancedName_組が空ならnullを返す()
    {
        var ability = CreateAbility();

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs(_seiryu)));
    }

    // Conditionsがnullなら組無しとして扱い、例外を投げずにnullを返す
    [Test]
    public void ResolveEnhancedName_Conditionsがnullならnullを返す()
    {
        var ability = CreateAbility();
        ability.Conditions = null;

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs(_seiryu)));
    }

    // 2番目の組だけが当てはまるとき、その組のEnhancedNameを返す(先頭の組だけを見ているわけではない)
    [Test]
    public void ResolveEnhancedName_2番目の組だけが当てはまるとその組のEnhancedNameを返す()
    {
        var ability = CreateAbility(
            Condition(_seiryu, "青龍版"),
            Condition(_nureba, "濡烏版"));

        Assert.AreEqual("濡烏版", ability.ResolveEnhancedName(ContextWithBuffs(_nureba)));
    }

    // 複数の組が同時に当てはまるとき、先頭の組のEnhancedNameを返す(後ろの組で上書きされない)
    [Test]
    public void ResolveEnhancedName_複数の組が当てはまると先頭の組のEnhancedNameを返す()
    {
        var ability = CreateAbility(
            Condition(_seiryu, "青龍版"),
            Condition(_nureba, "濡烏版"));

        Assert.AreEqual("青龍版", ability.ResolveEnhancedName(ContextWithBuffs(_nureba, _seiryu)));
    }

    // 複数の組が当てはまり、先頭の組のEnhancedNameが空のとき、後ろの組のEnhancedNameへフォールバックせずnullを返す
    // (CalculateAttackCountと同じく先頭の組が選ばれるため、表示名と攻撃回数の組がずれない)
    [Test]
    public void ResolveEnhancedName_先頭の当てはまる組のEnhancedNameが空なら後ろの組へフォールバックせずnullを返す()
    {
        var ability = CreateAbility(
            Condition(_seiryu, ""),
            Condition(_nureba, "濡烏版"));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs(_nureba, _seiryu)));
    }

    // RequiredBuffがnullの組は飛ばされ、後ろの当てはまる組のEnhancedNameを返す
    [Test]
    public void ResolveEnhancedName_RequiredBuffがnullの組は飛ばされ後ろの組のEnhancedNameを返す()
    {
        var ability = CreateAbility(
            Condition(null, "無視される名前"),
            Condition(_seiryu, "疾風斬り+"));

        Assert.AreEqual("疾風斬り+", ability.ResolveEnhancedName(ContextWithBuffs(_seiryu)));
    }

    // RequiredBuffがnullの組しか無いとき、(バフが1つも無くても)当てはまる扱いにならずnullを返す
    [Test]
    public void ResolveEnhancedName_RequiredBuffがnullの組しか無いとnullを返す()
    {
        var ability = CreateAbility(Condition(null, "無視される名前"));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs()));
    }

    // 判定対象は使用者自身(Self)のバフであり、味方・敵だけがそのバフをまとっていてもnullを返す
    [Test]
    public void ResolveEnhancedName_味方や敵だけがバフをまとっていてもnullを返す()
    {
        var ability = CreateAbility(Condition(_seiryu, "疾風斬り+"));
        var context = new FakeAbilityContext(
            self: new FakeBuffState(),
            allies: new[] { new FakeBuffState(_seiryu) },
            enemies: new[] { new FakeBuffState(_seiryu) });

        Assert.IsNull(ability.ResolveEnhancedName(context));
    }

    // 土台のNameは変化後の名前として扱われない(当てはまる組が無いときにNameを返さない)
    [Test]
    public void ResolveEnhancedName_当てはまる組が無いとき土台のNameを返さない()
    {
        var ability = CreateAbility(Condition(_seiryu, "疾風斬り+"));

        Assert.AreNotEqual(ability.Name, ability.ResolveEnhancedName(ContextWithBuffs()));
    }

    // EnhancedNameの追加で既存の差し替え(攻撃回数)が壊れず、表示名と同じ組の攻撃回数が使われる
    [Test]
    public void CalculateAttackCount_EnhancedNameを設定しても当てはまる組の攻撃回数を返す()
    {
        var ability = CreateAbility(Condition(_seiryu, "疾風斬り+", attackCount: 4));

        Assert.AreEqual(4, ability.CalculateAttackCount(ContextWithBuffs(_seiryu)));
    }

    BuffConditionalAbilityDataAsset CreateAbility(params BuffConditionalAbilityDataAsset.BuffCondition[] conditions)
    {
        var ability = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ability.Name = "疾風斬り";
        ability.AttackCount = BaseAttackCount;
        ability.MotionStateName = BaseStateName;
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>(conditions);
        _created.Add(ability);
        return ability;
    }

    static BuffConditionalAbilityDataAsset.BuffCondition Condition(BuffDataAsset requiredBuff, string enhancedName, int attackCount = 4) =>
        new BuffConditionalAbilityDataAsset.BuffCondition
        {
            RequiredBuff = requiredBuff,
            AttackCount = attackCount,
            MotionStateName = BaseStateName + "_Enhanced",
            EnhancedName = enhancedName,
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
