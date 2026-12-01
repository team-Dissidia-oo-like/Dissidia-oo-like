using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// ボルテージャーの通常攻撃の実アセットが、ボルテージの段階に応じて方針どおりの攻撃回数・ステート・表示名になること、
// および段階ごとのモーションの検証。根拠: チケット#420本文「実装方針」
// 段階によらない値(型・威力・土台の攻撃回数・登録など)は NormalAttackAssets_Test が検証する。
// アセットの読み込みのみで、書き換えは行わない。
//
// 観点:
// - 段階: ボルテージ1〜10の全値(全段階の下限・上限を含む)で、攻撃回数・ステート・表示名・実際のヒット数
// - 実行: 1発の威力が段階で変わらないこと、使用回数・大地の魔力がどの段階でも#418どおりであること
// - モーション: 段階ごとのステート・切り出し元・長さ・イベントの数・Neutralへの遷移
// - 対象外: ボルテージ0以下・11以上(値の範囲は1〜10で、方針にも無い)、OnHitの時刻・OnApproachTarget(方針に無い)
public class VoltagerNormalAttackAssets_Test
{
    const string AssetPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Voltager/通常攻撃.asset";
    const string NagiharaiPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Voltager/薙ぎ払い（可変）.asset";
    const string PlayerDataPath = "Assets/Project/Addressable/CharacterData/Player/PlayerData 5.asset";
    const string EarthPowerPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/大地の魔力.asset";
    const string ControllerPath = "Assets/Project/Animation/voltager/voltager.controller";
    const string FbxPath = "Assets/Project/3dModel/origin/voltager.fbx";
    // #418で作られたときのGUIDとId
    const string OriginalGuid = "d99b4fc11fad4d2697341e572b7cc755";
    const string OriginalId = "7507b51d-3c52-4bbf-93f1-a7a074251088";
    const string BaseStateName = "NormalAttack";
    const string NeutralStateName = "Neutral";

    // ボルテージ1〜10で期待される攻撃回数(添字0がボルテージ1)
    static readonly int[] HitCounts = { 1, 1, 2, 2, 3, 3, 3, 4, 4, 5 };

    // ボルテージと、その値で期待される攻撃回数
    static IEnumerable<TestCaseData> Voltages() => HitCounts.Select((count, i) => new TestCaseData(i + 1, count));

    AbilityUseTestFixture _battle;

    [SetUp]
    public void SetUp() => _battle = new AbilityUseTestFixture();

    [TearDown]
    public void TearDown() => _battle.Dispose();

    // ---- アセット ----

    // 型を変えてもアセットのGUIDは変わらない
    [Test]
    public void Guid_変わらない()
    {
        Assert.AreEqual(OriginalGuid, AssetDatabase.AssetPathToGUID(AssetPath));
    }

    // 型を変えてもIdは変わらない
    [Test]
    public void Id_変わらない()
    {
        Assert.AreEqual(OriginalId, Load<AbilityDataAsset>(AssetPath).Id);
    }

    // Voltageは、薙ぎ払い（可変）と同じ特殊パラメータである
    [Test]
    public void Voltage_薙ぎ払いと同じ特殊パラメータである()
    {
        var expected = Load<VoltageTieredAbilityDataAsset>(NagiharaiPath).Voltage;
        Assert.IsNotNull(expected, "薙ぎ払いのVoltageが無いとこのテストの意味がないため");

        Assert.AreSame(expected, LoadNormalAttack().Voltage);
    }

    // 段階のMinVoltageは、1・3・5・8・10の5つがこの順に並ぶ
    [Test]
    public void Tiers_MinVoltageが方針どおりの順に並ぶ()
    {
        CollectionAssert.AreEqual(new[] { 1, 3, 5, 8, 10 }, LoadNormalAttack().Tiers.Select(t => t.MinVoltage).ToList());
    }

    // 段階の攻撃回数は、1・2・3・4・5の順に並ぶ
    [Test]
    public void Tiers_攻撃回数が1から5の順に並ぶ()
    {
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, LoadNormalAttack().Tiers.Select(t => t.AttackCount).ToList());
    }

    // 詳細説明文に、ボルテージの段階に応じて攻撃回数が1〜5回に増えることが書かれている(表記の細部は縛らない)
    [Test]
    public void Description_ボルテージに応じて1から5回に増えることが書かれている()
    {
        var description = LoadNormalAttack().Description;

        StringAssert.Contains("ボルテージ", description);
        StringAssert.IsMatch("[1１]\\s*[〜～~]\\s*[5５]\\s*回", description);
    }

    // ---- ボルテージごとの解決 ----

    // ボルテージ1〜2で1回、3〜4で2回、5〜7で3回、8〜9で4回、10で5回になる
    [TestCaseSource(nameof(Voltages))]
    public void CalculateAttackCount_ボルテージの段階の攻撃回数になる(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);

        Assert.AreEqual(hitCount, ability.CalculateAttackCount(_battle.Context()));
    }

    // 再生するステートは、1回なら「NormalAttack」、2回以上なら「NormalAttack_回数」になる
    [TestCaseSource(nameof(Voltages))]
    public void ResolveMotionStateName_ボルテージの段階のステートになる(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);

        Assert.AreEqual(StateName(hitCount), ability.ResolveMotionStateName(_battle.Context()));
    }

    // パネルの名前は、1回の段階では変化なし(裏返らない)、2回の段階から1つずつ「+」が増える
    [TestCase(1, null)]
    [TestCase(2, null)]
    [TestCase(3, "通常攻撃+")]
    [TestCase(4, "通常攻撃+")]
    [TestCase(5, "通常攻撃++")]
    [TestCase(6, "通常攻撃++")]
    [TestCase(7, "通常攻撃++")]
    [TestCase(8, "通常攻撃+++")]
    [TestCase(9, "通常攻撃+++")]
    [TestCase(10, "通常攻撃++++")]
    public void ResolveEnhancedName_ボルテージの段階の表示名になる(int voltage, string expected)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);

        Assert.AreEqual(expected, ability.ResolveEnhancedName(_battle.Context()));
    }

    // ---- 戦闘での実行 ----

    // 使うと、ボルテージの段階の攻撃回数ぶんのヒットが要求される
    [TestCaseSource(nameof(Voltages))]
    public void 実行_ヒット数がボルテージの段階の攻撃回数になる(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);

        _battle.Execute(ability);

        Assert.AreEqual(hitCount, _battle.Received.Value.Hits.Count);
    }

    // 使うと、ボルテージの段階のステートの再生が要求される
    [TestCaseSource(nameof(Voltages))]
    public void 実行_ボルテージの段階のステートが要求される(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);

        _battle.Execute(ability);

        Assert.AreEqual(StateName(hitCount), _battle.Received.Value.MotionStateName);
    }

    // どの段階でも、全ヒットのダメージが威力30の1発の技と同じになる(段階で1発の威力は変わらない)
    [TestCaseSource(nameof(Voltages))]
    public void 実行_全ヒットのダメージが威力30の技の1発と同じ(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);
        _battle.Execute(_battle.CreateAbility("威力30の技", power: 30f));
        var expected = _battle.Damage();
        Assert.Greater(expected, 0, "比べるダメージが0だとこのテストの意味がないため");

        _battle.Execute(ability);

        CollectionAssert.AreEqual(Enumerable.Repeat(expected, hitCount).ToList(), HitDamages());
    }

    // どの段階でも、1ヒットの対象は選んだ敵1体だけである
    [TestCaseSource(nameof(Voltages))]
    public void 実行_全ヒットの対象が選んだ敵1体だけである(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);
        var target = _battle.Enemies[1];

        _battle.Execute(ability, target: target);

        CollectionAssert.AreEqual(
            Enumerable.Repeat(target, hitCount).ToList(),
            _battle.Received.Value.Hits.SelectMany(h => h.TargetDamages).Select(d => d.Target).ToList());
    }

    // どの段階でも、何度使った後でも使える(使用回数は無制限のまま)
    [TestCaseSource(nameof(Voltages))]
    public void 使用回数_どの段階でも何度使った後でも使える(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);

        _battle.ExecuteTimes(ability, 100);

        Assert.IsTrue(_battle.IsUsable(ability));
    }

    // どの段階でも、大地の魔力の倍率が、同じ威力・同じ攻撃回数の他の技と同じように全ヒットへ掛かる
    [TestCaseSource(nameof(Voltages))]
    public void 大地の魔力_全ヒットのダメージが同じ威力と回数の他の技と同じ(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);
        var earthPower = Load<NextAbilityBuffDataAsset>(EarthPowerPath);
        _battle.Apply(_battle.User, earthPower);
        _battle.Execute(_battle.CreateAbility("他の技", power: 30f, attackCount: hitCount));
        var expected = HitDamages();

        _battle.Apply(_battle.User, earthPower);
        _battle.Execute(ability);

        CollectionAssert.AreEqual(expected, HitDamages());
    }

    // どの段階でも、1回使うと大地の魔力が解除される
    [TestCaseSource(nameof(Voltages))]
    public void 大地の魔力_どの段階でも使うと解除される(int voltage, int hitCount)
    {
        var ability = LoadNormalAttack();
        SetVoltage(ability, voltage);
        var earthPower = Load<NextAbilityBuffDataAsset>(EarthPowerPath);
        _battle.Apply(_battle.User, earthPower);

        _battle.Execute(ability);

        Assert.IsFalse(_battle.HasEffect(_battle.User, earthPower));
    }

    // ---- モーション ----

    // 前提: ボルテージャーのモデルがモーションの再生に使うAnimatorのコントローラーは、voltager.controllerである
    [Test]
    public void 前提_モデルのAnimatorがvoltagerのコントローラーを使う()
    {
        var motionView = Load<PlayerDataAsset>(PlayerDataPath).ModelPrefab.GetComponentInChildren<AbilityMotion_ChildView>(true);

        Assert.AreEqual(ControllerPath, AssetDatabase.GetAssetPath(motionView.GetComponent<Animator>().runtimeAnimatorController));
    }

    // 段階ごとのステートがちょうど1つある
    [Test]
    public void モーション_ステートがある([Values(1, 2, 3, 4, 5)] int hitCount)
    {
        Assert.AreEqual(1, States().Count(s => s.name == StateName(hitCount)));
    }

    // 段階ごとのステートのクリップは、voltager.fbxの同名のクリップである
    [Test]
    public void モーション_ステートのクリップがfbxの同名のクリップである([Values(1, 2, 3, 4, 5)] int hitCount)
    {
        var clip = ResolveClip(hitCount);

        Assert.AreEqual((FbxPath, StateName(hitCount)), (AssetDatabase.GetAssetPath(clip), clip.name));
    }

    // 段階ごとのクリップは、NormalAttackのクリップと同じテイクから切り出されている
    [Test]
    public void モーション_NormalAttackと同じテイクから切り出されている([Values(2, 3, 4, 5)] int hitCount)
    {
        Assert.AreEqual(ImportSettings(BaseStateName).takeName, ImportSettings(StateName(hitCount)).takeName);
    }

    // 段階ごとのクリップの長さは、NormalAttackのクリップと同じである
    [Test]
    public void モーション_長さがNormalAttackと同じ([Values(2, 3, 4, 5)] int hitCount)
    {
        Assert.AreEqual(ResolveClip(1).length, ResolveClip(hitCount).length, 0.0001f);
    }

    // 段階ごとのクリップのOnHitイベントの数が、その段階の攻撃回数と一致する
    [Test]
    public void モーション_OnHitの数が攻撃回数と一致する([Values(1, 2, 3, 4, 5)] int hitCount)
    {
        Assert.AreEqual(hitCount, CountEvents(hitCount, nameof(AbilityMotion_ChildView.OnHit)));
    }

    // 段階ごとのクリップのOnMotionEndイベントが1つだけある
    [Test]
    public void モーション_OnMotionEndが1つある([Values(1, 2, 3, 4, 5)] int hitCount)
    {
        Assert.AreEqual(1, CountEvents(hitCount, nameof(AbilityMotion_ChildView.OnMotionEnd)));
    }

    // 段階ごとのステートから出る遷移は1つで、Neutralへ戻る
    [Test]
    public void モーション_遷移先がNeutralだけである([Values(1, 2, 3, 4, 5)] int hitCount)
    {
        var destinations = ResolveState(hitCount).transitions
            .Select(t => t.destinationState != null ? t.destinationState.name : null)
            .ToList();

        CollectionAssert.AreEqual(new[] { NeutralStateName }, destinations);
    }

    // Neutralへの遷移は、条件なしで、クリップを最後まで再生し終えたときに始まる
    [Test]
    public void モーション_終わったら条件なしでNeutralへ戻る([Values(1, 2, 3, 4, 5)] int hitCount)
    {
        var transition = ResolveState(hitCount).transitions
            .SingleOrDefault(t => t.destinationState != null && t.destinationState.name == NeutralStateName);
        Assert.IsNotNull(transition, "Neutralへの遷移が無い");

        Assert.AreEqual((true, 1f, 0), (transition.hasExitTime, transition.exitTime, transition.conditions.Length));
    }

    // ---- helpers ----

    static VoltageTieredAbilityDataAsset LoadNormalAttack() => Load<VoltageTieredAbilityDataAsset>(AssetPath);

    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        Assert.IsNotNull(asset, $"アセットが読み込めない: {path}");
        return asset;
    }

    static string StateName(int hitCount) => hitCount == 1 ? BaseStateName : $"{BaseStateName}_{hitCount}";

    // 使用者のボルテージを、戦闘中と同じく登録してから指定の値まで増やす
    void SetVoltage(VoltageTieredAbilityDataAsset ability, int voltage)
    {
        var manager = _battle.SpecialParameterManager;
        Assert.IsNotNull(ability.Voltage, "Voltageが未設定");
        manager.Register(_battle.User.Id, ability.Voltage);
        manager.Increment(_battle.User.Id, ability.Voltage, voltage - manager.GetValue(_battle.User.Id, ability.Voltage));
        Assert.AreEqual(voltage, manager.GetValue(_battle.User.Id, ability.Voltage), "事前条件としてボルテージが指定の値であること");
    }

    // 直近の要求の、全ヒットのダメージ(ヒット順)
    List<int> HitDamages() => _battle.Received.Value.Hits.Select(h => h.TargetDamages.Single().Damage).ToList();

    // 実行時にAnimator.Playが再生する0番レイヤーのステート
    static List<AnimatorState> States() =>
        Load<AnimatorController>(ControllerPath).layers[0].stateMachine.states.Select(s => s.state).ToList();

    static AnimatorState ResolveState(int hitCount)
    {
        var state = States().FirstOrDefault(s => s.name == StateName(hitCount));
        Assert.IsNotNull(state, $"voltager.controllerにステート「{StateName(hitCount)}」が無い");
        return state;
    }

    static AnimationClip ResolveClip(int hitCount)
    {
        var clip = ResolveState(hitCount).motion as AnimationClip;
        Assert.IsNotNull(clip, $"ステート「{StateName(hitCount)}」のモーションがアニメーションクリップではない");
        return clip;
    }

    static ModelImporterClipAnimation ImportSettings(string clipName)
    {
        var settings = ((ModelImporter)AssetImporter.GetAtPath(FbxPath)).clipAnimations.FirstOrDefault(c => c.name == clipName);
        Assert.IsNotNull(settings, $"voltager.fbxにクリップ「{clipName}」が無い");
        return settings;
    }

    static int CountEvents(int hitCount, string functionName) =>
        AnimationUtility.GetAnimationEvents(ResolveClip(hitCount)).Count(e => e.functionName == functionName);
}
