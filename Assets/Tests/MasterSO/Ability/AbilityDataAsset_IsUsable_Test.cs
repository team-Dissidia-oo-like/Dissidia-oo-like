using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// AbilityDataAsset.RequiredBuffs と IsUsable(IAbilityContext) の判定を検証する(D-145)。
// 「使用者(Self)が RequiredBuffs をすべてまとっていれば使える。空なら常に使える。null要素は警告して無視する」
public class AbilityDataAsset_IsUsable_Test
{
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

    // RequiredBuffsが空なら、バフを何もまとっていなくても使える
    [Test]
    public void IsUsable_RequiredBuffsが空ならバフが無くても使える()
    {
        var ability = CreateAbility();

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs()));
    }

    // RequiredBuffsが空なら、無関係なバフをまとっていても使える(バフの有無に左右されない)
    [Test]
    public void IsUsable_RequiredBuffsが空なら無関係なバフをまとっていても使える()
    {
        var ability = CreateAbility();

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs(_unrelated)));
    }

    // 必要なバフが1つで、それをまとっていれば使える
    [Test]
    public void IsUsable_必要なバフを1つまとっていると使える()
    {
        var ability = CreateAbility(_seiryu);

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs(_seiryu)));
    }

    // 必要なバフが1つで、バフを何もまとっていなければ使えない
    [Test]
    public void IsUsable_必要なバフをまとっていないと使えない()
    {
        var ability = CreateAbility(_seiryu);

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs()));
    }

    // 必要なバフとは別のバフ(無関係なバフ)だけをまとっていても使えない
    [Test]
    public void IsUsable_無関係なバフだけをまとっていると使えない()
    {
        var ability = CreateAbility(_seiryu);

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_unrelated)));
    }

    // 憑依斬(青龍)相当: 青龍の加護が必要なアビリティは、濡烏の加護だけでは使えない(加護同士を取り違えない)
    [Test]
    public void IsUsable_別の加護だけをまとっていると使えない()
    {
        var ability = CreateAbility(_seiryu);

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_nureba)));
    }

    // 必要なバフに加えて無関係なバフもまとっていても使える(余分なバフで使えなくならない)
    [Test]
    public void IsUsable_必要なバフに加えて無関係なバフをまとっていても使える()
    {
        var ability = CreateAbility(_seiryu);

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs(_unrelated, _seiryu)));
    }

    // 必要なバフが2つで、両方まとっていれば使える
    [Test]
    public void IsUsable_必要なバフを2つともまとっていると使える()
    {
        var ability = CreateAbility(_seiryu, _nureba);

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs(_seiryu, _nureba)));
    }

    // 必要なバフが2つで、1つ目だけまとっている(2つ目が欠けている)と使えない(「どれか1つ」ではなく「すべて」で判定する)
    [Test]
    public void IsUsable_必要なバフの2つ目が欠けていると使えない()
    {
        var ability = CreateAbility(_seiryu, _nureba);

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_seiryu)));
    }

    // 必要なバフが2つで、2つ目だけまとっている(1つ目が欠けている)と使えない(先頭だけ/末尾だけを見ているわけではない)
    [Test]
    public void IsUsable_必要なバフの1つ目が欠けていると使えない()
    {
        var ability = CreateAbility(_seiryu, _nureba);

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_nureba)));
    }

    // 判定対象は使用者自身(Self)のバフであり、味方・敵が必要なバフをまとっていても使えない
    [Test]
    public void IsUsable_味方や敵だけが必要なバフをまとっていても使えない()
    {
        var ability = CreateAbility(_seiryu);
        var context = new FakeAbilityContext(
            self: new FakeBuffState(),
            allies: new[] { new FakeBuffState(_seiryu) },
            enemies: new[] { new FakeBuffState(_seiryu) });

        Assert.IsFalse(ability.IsUsable(context));
    }

    // RequiredBuffsにnull要素が混じっていても、それは無視され、残りの必要なバフをまとっていれば使える
    [Test]
    public void IsUsable_null要素は無視され残りの必要なバフをまとっていれば使える()
    {
        var ability = CreateAbility(null, _seiryu);
        LogAssert.Expect(LogType.Warning, AnyMessage);

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs(_seiryu)));
    }

    // RequiredBuffsにnull要素が混じっていても、残りの必要なバフをまとっていなければ使えない(null要素で判定全体が素通りにならない)
    [Test]
    public void IsUsable_null要素があっても残りの必要なバフをまとっていなければ使えない()
    {
        var ability = CreateAbility(null, _seiryu);
        LogAssert.Expect(LogType.Warning, AnyMessage);

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs()));
    }

    // RequiredBuffsがnull要素だけなら、無視した結果「必要なバフ無し」と同じになり、バフが無くても使える
    [Test]
    public void IsUsable_null要素だけならバフが無くても使える()
    {
        var ability = CreateAbility(new BuffDataAsset[] { null });
        LogAssert.Expect(LogType.Warning, AnyMessage);

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs()));
    }

    // RequiredBuffsにnull要素があるとき、想定外の設定として警告ログが出る
    [Test]
    public void IsUsable_null要素があると警告ログを出す()
    {
        var ability = CreateAbility(null, _seiryu);
        LogAssert.Expect(LogType.Warning, AnyMessage);

        ability.IsUsable(ContextWithBuffs(_seiryu));
    }

    // 使用条件は派生クラスでも本体の欄で付けられる(D-145): BuffConditionalAbilityDataAssetでもRequiredBuffsを満たさなければ使えない
    [Test]
    public void IsUsable_BuffConditionalAbilityDataAssetでも必要なバフをまとっていないと使えない()
    {
        var ability = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>();
        ability.RequiredBuffs = new[] { _seiryu };
        _created.Add(ability);

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs()));
    }

    // 使用条件は派生クラスでも本体の欄で付けられる(D-145): BuffConditionalAbilityDataAssetでもRequiredBuffsを満たせば使える
    [Test]
    public void IsUsable_BuffConditionalAbilityDataAssetでも必要なバフをまとっていると使える()
    {
        var ability = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>();
        ability.RequiredBuffs = new[] { _seiryu };
        _created.Add(ability);

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs(_seiryu)));
    }

    AbilityDataAsset CreateAbility(params BuffDataAsset[] requiredBuffs)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.RequiredBuffs = requiredBuffs;
        _created.Add(ability);
        return ability;
    }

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
