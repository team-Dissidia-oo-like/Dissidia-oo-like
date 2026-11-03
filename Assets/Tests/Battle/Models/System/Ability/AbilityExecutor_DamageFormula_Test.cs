using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static ActivationConditionTestHelper;

// ダメージの式(チケット#366「ダメージ・回復量の計算式の変更」の仕様節)の検証。
//   ダメージ = max(0, Power × (使用者のAttack / 使用者の素のAttack) × (256 − 対象のDefense) / (256 − 100)
//                  × (1 − 属性耐性) × (1 − 攻撃属性耐性) × 対象の被ダメージ軽減の倍率 × 使用者の与ダメージ倍率)
//            × クリティカル倍率(出たとき1.5)。最後に四捨五入して整数にする
//   端の扱い: 素のAttackが0以下ならAttackの比は1倍。Defenseが256を超えても防御の倍率は0未満にしない
//   反撃・トラップ・敵AIの「倒せる」予測も同じ式
// 期待値はすべて仕様の式から手で計算した値。四捨五入の .5 ちょうど(銀行丸めとの差が出る値)は避けて組む。
// 共通の数値: Defense 22 は防御の倍率 (256 − 22) / 156 = 1.5 ちょうど。素のAttack 80 → Attack 96 は比 1.2
public class AbilityExecutor_DamageFormula_Test
{
    const float BaseAttack = 80f;
    const float BuffedAttack = 96f;   // 素の1.2倍
    const float Defense22 = 22f;      // 防御の倍率1.5

    FormulaBattleFixture _f;

    [TearDown]
    public void TearDown() => _f?.Dispose();

    // 使用者=味方0、対象=敵0..(人数分)。使用者の素のAttackはuserBaseAttack
    (CharacterStatus User, CharacterStatus Target) Setup(float userBaseAttack = BaseAttack, int enemyCount = 1)
    {
        _f = FormulaBattleFixture.Create(new[] { userBaseAttack }, Enumerable.Repeat(0f, enemyCount).ToArray());
        return (_f.Players[0], _f.Enemies[0]);
    }

    int DamageOnce(AbilityDataAsset ability, CharacterStatus user, CharacterStatus target) =>
        FormulaBattleFixture.AmountOf(_f.Execute(ability, user, selectedTarget: target), 0, target);

    // ---- 式の各因子(Attackの比・Defense・Power) ----

    // Attackの比とDefenseの倍率とPowerの組み合わせで、1発のダメージが仕様の式どおりになる
    // (素のAttack, 今のAttack, 対象のDefense, Power) → 期待ダメージ
    [TestCase(80f, 80f, 100f, 50f, ExpectedResult = 50, TestName = "数値例_素のAttackでDefense100に当てるとPowerどおり50")]
    [TestCase(80f, 80f, 20f, 50f, ExpectedResult = 76, TestName = "数値例_Defense20なら50×236÷156で76")]
    [TestCase(80f, 96f, 100f, 50f, ExpectedResult = 60, TestName = "数値例_Attackが素の1点2倍なら60")]
    [TestCase(10f, 10f, 100f, 50f, ExpectedResult = 50, TestName = "素のAttackが小さいキャラでも基準の相手にはPowerどおり")]
    [TestCase(300f, 300f, 100f, 50f, ExpectedResult = 50, TestName = "素のAttackが大きいキャラでも基準の相手にはPowerどおり")]
    [TestCase(20f, 20f, 100f, 50f, ExpectedResult = 50, TestName = "AttackがDefenseを下回っていてもダメージが0にならない")]
    [TestCase(80f, 40f, 100f, 50f, ExpectedResult = 25, TestName = "Attackが素の半分ならダメージも半分")]
    [TestCase(80f, 0f, 100f, 50f, ExpectedResult = 0, TestName = "Attackが0ならダメージ0")]
    [TestCase(80f, -40f, 100f, 50f, ExpectedResult = 0, TestName = "Attackが負でもダメージは負にならず0")]
    [TestCase(80f, 80f, 0f, 50f, ExpectedResult = 82, TestName = "Defense0なら50×256÷156で82")]
    [TestCase(80f, 80f, 22f, 40f, ExpectedResult = 60, TestName = "Defense22なら防御の倍率1点5で60")]
    [TestCase(80f, 96f, 22f, 40f, ExpectedResult = 72, TestName = "Attackの比とDefenseの倍率は掛け合わされる")]
    [TestCase(80f, 80f, 255f, 156f, ExpectedResult = 1, TestName = "境界_Defense255なら上限まで1残り0にならない")]
    [TestCase(80f, 80f, 256f, 50f, ExpectedResult = 0, TestName = "境界_Defense256ちょうどでダメージ0")]
    [TestCase(80f, 80f, 300f, 50f, ExpectedResult = 0, TestName = "境界_Defenseが256を超えてもダメージは負にならず0")]
    [TestCase(80f, -80f, 300f, 50f, ExpectedResult = 0, TestName = "端_Attackが負でDefenseが256超えでも負同士で正のダメージにならない")]
    [TestCase(0f, 0f, 100f, 50f, ExpectedResult = 50, TestName = "端_素のAttackが0ならAttackの比は1倍")]
    [TestCase(0f, 30f, 100f, 50f, ExpectedResult = 50, TestName = "端_素のAttackが0ならAttackが上がっていても比は1倍")]
    [TestCase(-10f, -10f, 100f, 50f, ExpectedResult = 50, TestName = "端_素のAttackが負ならAttackの比は1倍")]
    [TestCase(-10f, 20f, 22f, 40f, ExpectedResult = 60, TestName = "端_素のAttackが負でもDefenseの倍率は掛かる")]
    [TestCase(80f, 80f, 100f, 0f, ExpectedResult = 0, TestName = "Power0ならダメージ0")]
    [TestCase(80f, 80f, 100f, -10f, ExpectedResult = 0, TestName = "Powerが負でもダメージは負にならず0")]
    public int Execute_1発のダメージが仕様の式どおりになる(float userBaseAttack, float userAttack, float targetDefense, float power)
    {
        var (user, target) = Setup(userBaseAttack);
        user.Attack = userAttack;
        target.Defense = targetDefense;

        return DamageOnce(_f.CreateAbility(power), user, target);
    }

    // Attackの比は「使用者自身の」素のAttackとの比で、対象のAttackは関係しない
    [Test]
    public void Execute_対象のAttackの増減はダメージに影響しない()
    {
        _f = FormulaBattleFixture.Create(new[] { BaseAttack }, new[] { 50f });
        var user = _f.Players[0];
        var target = _f.Enemies[0];
        target.Attack = 200f;

        Assert.AreEqual(50, DamageOnce(_f.CreateAbility(50f), user, target));
    }

    // デバフでAttackが下がると、素のAttackとの比でダメージが下がる(素80→64で0.8倍: 50→40)
    [Test]
    public void Execute_攻撃力ダウンでAttackが下がるとその比でダメージが下がる()
    {
        var (user, target) = Setup();
        _f.Give(user, _f.CreateAttackDown(16f), target);

        Assert.AreEqual(40, DamageOnce(_f.CreateAbility(50f), user, target));
    }

    // ---- 四捨五入 ----

    // 1発の値は最後に四捨五入して整数にする
    // (素のAttack, 今のAttack, 対象のDefense, Power) → 期待ダメージ
    [TestCase(80f, 80f, 100f, 10.4f, ExpectedResult = 10, TestName = "端数が0点5未満なら切り捨て")]
    [TestCase(80f, 80f, 100f, 10.6f, ExpectedResult = 11, TestName = "端数が0点5より大きければ切り上げ")]
    [TestCase(80f, 80f, 20f, 1f, ExpectedResult = 2, TestName = "Defenseの倍率で生じた端数も丸める_1×236÷156は1点51で2")]
    // 10 × 4/3 × 206/156 = 17.607… → 18(Attackの比の段階で13に丸めると 13 × 206/156 = 17.17 → 17 になってしまう)
    [TestCase(3f, 4f, 50f, 10f, ExpectedResult = 18, TestName = "途中で丸めず最後に1回だけ丸める")]
    public int Execute_1発の値は最後に四捨五入される(float userBaseAttack, float userAttack, float targetDefense, float power)
    {
        var (user, target) = Setup(userBaseAttack);
        user.Attack = userAttack;
        target.Defense = targetDefense;

        return DamageOnce(_f.CreateAbility(power), user, target);
    }

    // ---- 既存の倍率との組み合わせ ----

    // 属性耐性・攻撃属性耐性はDefenseの倍率を掛けた後の値にさらに掛かる(Power60・Defense22 → 90 が基準)
    // (火属性耐性, 近接耐性) → 期待ダメージ
    [TestCase(0.5f, 0f, ExpectedResult = 45, TestName = "属性耐性0点5なら90の半分で45")]
    [TestCase(-0.5f, 0f, ExpectedResult = 135, TestName = "属性弱点マイナス0点5なら90の1点5倍で135")]
    [TestCase(0f, 0.2f, ExpectedResult = 72, TestName = "攻撃属性耐性0点2なら90の0点8倍で72")]
    [TestCase(0.5f, 0.2f, ExpectedResult = 36, TestName = "属性耐性と攻撃属性耐性は掛け合わされる")]
    [TestCase(1f, 0f, ExpectedResult = 0, TestName = "属性耐性1なら0")]
    [TestCase(1.5f, 0f, ExpectedResult = 0, TestName = "属性耐性が1を超えて吸収相当でもダメージは負にならず0")]
    public int Execute_属性耐性と攻撃属性耐性が掛かる(float fireResistance, float meleeResistance)
    {
        var (user, target) = Setup();
        target.Defense = Defense22;
        target.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = fireResistance } };
        target.AttackTypeResistance = new List<AttackTypeResistanceEntry> { new() { Type = AttackType.Melee, Value = meleeResistance } };

        return DamageOnce(_f.CreateAbility(60f, attribute: AttributeType.Fire, attackType: AttackType.Melee), user, target);
    }

    // Attackの比と属性耐性も掛け合わされる(60 × 1.2 × 1.5 × 0.5 = 54)
    [Test]
    public void Execute_Attackの比と属性耐性が掛け合わされる()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;
        target.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.5f } };

        Assert.AreEqual(54, DamageOnce(_f.CreateAbility(60f, attribute: AttributeType.Fire), user, target));
    }

    // 対象の被ダメージ軽減(気合0.3)が掛かる(40 × 1.2 × 1.5 = 72 → ×0.7 = 50.4 → 50)
    [Test]
    public void Execute_対象の被ダメージ軽減の倍率が掛かる()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;
        _f.Give(target, _f.CreateReduction(0.3f));

        Assert.AreEqual(50, DamageOnce(_f.CreateAbility(40f), user, target));
    }

    // 使用者の与ダメージ倍率(0.97)が掛かる(100 × 1.2 × 1.5 = 180 → ×0.97 = 174.6 → 175)
    [Test]
    public void Execute_使用者の与ダメージ倍率が掛かる()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;
        _f.Give(user, _f.CreateDamageDealtDown(0.03f), target);

        Assert.AreEqual(175, DamageOnce(_f.CreateAbility(100f), user, target));
    }

    // クリティカルが出たら1.5倍(40 × 1.2 × 1.5 = 72 → ×1.5 = 108)
    [Test]
    public void Execute_クリティカルが出ると1点5倍になる()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;
        _f.Give(user, _f.CreateCriticalRate(1f));

        var request = _f.Execute(_f.CreateAbility(40f), user, selectedTarget: target, random: new CriticalRollSource(new[] { 0 }));

        var hit = request.Hits[0].TargetDamages.Single(d => d.Target == target);
        Assert.IsTrue(hit.IsCritical, "前提: クリティカルが出ていない");
        Assert.AreEqual(108, hit.Damage);
    }

    // クリティカルでも、max(0, …)で0になった値は0のまま(Defense 300)
    [Test]
    public void Execute_クリティカルでも0のダメージは0のまま()
    {
        var (user, target) = Setup();
        target.Defense = 300f;
        _f.Give(user, _f.CreateCriticalRate(1f));

        var request = _f.Execute(_f.CreateAbility(40f), user, selectedTarget: target, random: new CriticalRollSource(new[] { 0 }));

        Assert.AreEqual(0, FormulaBattleFixture.AmountOf(request, 0, target));
    }

    // 次の1回を強めるバフ(大地の魔力1.05)の倍率も掛かる(72 × 1.05 = 75.6 → 76)
    [Test]
    public void Execute_次の1回を強めるバフの倍率が掛かる()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;
        _f.Give(user, _f.CreateNextAbility(1.05f));

        var request = _f.Execute(_f.CreateAbility(40f), user, selectedTarget: target, abilityUseManager: new AbilityUseManager());

        Assert.AreEqual(76, FormulaBattleFixture.AmountOf(request, 0, target));
    }

    // ---- 多段・全体 ----

    // 多段攻撃は1発ごとに同じ式で、全ヒット同じ値(72, 72, 72)
    [Test]
    public void Execute_多段攻撃は1発ごとに同じ式の値になる()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;

        var request = _f.Execute(_f.CreateAbility(40f, attackCount: 3), user, selectedTarget: target);

        CollectionAssert.AreEqual(new[] { 72, 72, 72 }, request.Hits.Select(h => h.TargetDamages.Single(d => d.Target == target).Damage).ToArray());
    }

    // 全体攻撃では、対象ごとにその対象のDefenseで倍率が決まる(Defense22 → 72、Defense100 → 48)
    [Test]
    public void Execute_全体攻撃は対象ごとのDefenseで倍率が決まる()
    {
        var (user, _) = Setup(enemyCount: 2);
        user.Attack = BuffedAttack;
        _f.Enemies[0].Defense = Defense22;
        _f.Enemies[1].Defense = 100f;

        var request = _f.Execute(_f.CreateAbility(40f, target: AbilityTarget.All), user);

        Assert.AreEqual(72, FormulaBattleFixture.AmountOf(request, 0, _f.Enemies[0]), "Defense22の敵");
        Assert.AreEqual(48, FormulaBattleFixture.AmountOf(request, 0, _f.Enemies[1]), "Defense100の敵");
    }

    // 算出したダメージがHPに反映される(NotifyHitで72減る)
    [Test]
    public void NotifyHit_式どおりのダメージがHPから減る()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;
        var state = new AbilityMotionState();
        _f.Execute(_f.CreateAbility(40f), user, state, target);

        state.NotifyHit();

        Assert.AreEqual(FormulaBattleFixture.Hp - 72, target.CurrentHp.CurrentValue);
    }

    // ---- 反撃 ----

    // 反撃も同じ式: 反撃する側のAttackの比と、攻撃者のDefenseで決まる(40 × 1.2 × 1.5 = 72)
    [Test]
    public void ExecuteCounter_反撃も同じ式でダメージが決まる()
    {
        var (counterer, attacker) = Setup();
        counterer.Attack = BuffedAttack;
        attacker.Defense = Defense22;

        var request = _f.ExecuteCounter(_f.CreateAbility(40f), counterer, attacker);

        Assert.AreEqual(72, FormulaBattleFixture.AmountOf(request, 0, attacker));
    }

    // 反撃でも、攻撃者のDefenseが256を超えればダメージは0(負にならない)
    [Test]
    public void ExecuteCounter_攻撃者のDefenseが256を超えるとダメージ0()
    {
        var (counterer, attacker) = Setup();
        attacker.Defense = 300f;

        var request = _f.ExecuteCounter(_f.CreateAbility(40f), counterer, attacker);

        Assert.AreEqual(0, FormulaBattleFixture.AmountOf(request, 0, attacker));
    }

    // 反撃する側の素のAttackが0なら、Attackの比は1倍(40 × 1.5 = 60)
    [Test]
    public void ExecuteCounter_反撃する側の素のAttackが0ならAttackの比は1倍()
    {
        var (counterer, attacker) = Setup(userBaseAttack: 0f);
        counterer.Attack = 30f;
        attacker.Defense = Defense22;

        var request = _f.ExecuteCounter(_f.CreateAbility(40f), counterer, attacker);

        Assert.AreEqual(60, FormulaBattleFixture.AmountOf(request, 0, attacker));
    }

    // ---- トラップ ----

    // トラップも同じ式: 付けたキャラのAttackの比と、当たるキャラのDefenseで決まり、トラップの倍率を掛ける(40 × 1.2 × 1.5 × 0.5 = 36)
    [Test]
    public void CreateRequests_トラップも同じ式でダメージが決まる()
    {
        var (setter, holder) = Setup();
        setter.Attack = BuffedAttack;
        holder.Defense = Defense22;
        _f.Give(holder, _f.CreateTrap(40f, 0.5f), setter);

        var request = TrapExecutor.CreateRequests(holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(36, FormulaBattleFixture.AmountOf(request, 0, holder));
    }

    // 誘発(絶対の大魔導士)で、状態効果の管理を渡さない経路でも同じ式(36)
    [Test]
    public void CreateTriggeredRequest_状態効果の管理なしでも同じ式でダメージが決まる()
    {
        var (setter, holder) = Setup();
        setter.Attack = BuffedAttack;
        holder.Defense = Defense22;
        var trap = _f.CreateTrap(40f, 0.5f);
        _f.Give(holder, trap, setter);
        var active = _f.Manager.GetActiveEffects(holder.Id).Single(e => e.Asset == trap);

        var request = TrapExecutor.CreateTriggeredRequest(new TrapTrigger(holder, active), _f.Characters);

        Assert.IsTrue(request.HasValue, "前提: 誘発の要求が作られていない");
        Assert.AreEqual(36, FormulaBattleFixture.AmountOf(request.Value, 0, holder));
    }

    // トラップを付けたキャラの素のAttackが0なら、Attackの比は1倍(40 × 1.5 × 0.5 = 30)
    [Test]
    public void CreateRequests_付けたキャラの素のAttackが0ならAttackの比は1倍()
    {
        var (setter, holder) = Setup(userBaseAttack: 0f);
        setter.Attack = 30f;
        holder.Defense = Defense22;
        _f.Give(holder, _f.CreateTrap(40f, 0.5f), setter);

        var request = TrapExecutor.CreateRequests(holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(30, FormulaBattleFixture.AmountOf(request, 0, holder));
    }

    // ---- 敵AIの予測 ----

    // 1発の予測は仕様の式の値(72)
    [Test]
    public void PredictDamagePerHit_仕様の式の値を返す()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;

        Assert.AreEqual(72, AbilityExecutor.PredictDamagePerHit(_f.CreateAbility(40f), user, target, _f.CreateContext(user)));
    }

    // 予測でも端の扱いは同じ: 素のAttackが0なら比1倍(40 × 1.5 = 60)
    [Test]
    public void PredictDamagePerHit_素のAttackが0ならAttackの比は1倍()
    {
        var (user, target) = Setup(userBaseAttack: 0f);
        user.Attack = 30f;
        target.Defense = Defense22;

        Assert.AreEqual(60, AbilityExecutor.PredictDamagePerHit(_f.CreateAbility(40f), user, target, _f.CreateContext(user)));
    }

    // 予測でも、Defenseが256を超えたら0(負にならない)
    [Test]
    public void PredictDamagePerHit_Defenseが256を超えると0()
    {
        var (user, target) = Setup();
        target.Defense = 300f;

        Assert.AreEqual(0, AbilityExecutor.PredictDamagePerHit(_f.CreateAbility(40f), user, target, _f.CreateContext(user)));
    }

    // 合計の予測は1発の値×攻撃回数(72 × 2 = 144)
    [Test]
    public void PredictTotalDamage_1発の値に攻撃回数を掛けた値を返す()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;

        Assert.AreEqual(144, AbilityExecutor.PredictTotalDamage(_f.CreateAbility(40f, attackCount: 2), user, target, _f.CreateContext(user)));
    }

    // 合計の予測で、気合は最初の1発だけに掛かる(50 + 72 = 122)
    [Test]
    public void PredictTotalDamage_気合は最初の1発だけに掛かる()
    {
        var (user, target) = Setup();
        user.Attack = BuffedAttack;
        target.Defense = Defense22;
        _f.Give(target, _f.CreateReduction(0.3f));

        Assert.AreEqual(122, AbilityExecutor.PredictTotalDamage(_f.CreateAbility(40f, attackCount: 2), user, target, _f.CreateContext(user)));
    }

    // 予測と実行の値が一致する(Attackの比・Defense・耐性を組み合わせた値で)
    [Test]
    public void PredictDamagePerHit_実行時の1発のダメージと一致する()
    {
        var (user, target) = Setup(userBaseAttack: 3f);
        user.Attack = 4f;
        target.Defense = 50f;
        target.AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Fire, Value = 0.25f } };
        var ability = _f.CreateAbility(10f, attribute: AttributeType.Fire);

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, user, target, _f.CreateContext(user));
        var actual = DamageOnce(ability, user, target);

        // 10 × 4/3 × 206/156 × 0.75 = 13.205… → 13
        Assert.AreEqual(13, actual, "前提: 実行時の値が仕様の式どおりでない");
        Assert.AreEqual(actual, predicted);
    }

    // 敵AIの「倒せる」は、新しい式の合計ダメージ(72)が現在HP以上なら成立する(現在HPちょうど72)
    [Test]
    public void CanDefeat_新しい式の合計が現在HPちょうどなら成立する()
    {
        var condition = UnityEngine.ScriptableObject.CreateInstance<CanDefeatConditionDataAsset>();
        var ability = UnityEngine.ScriptableObject.CreateInstance<AbilityDataAsset>();
        try
        {
            ability.Power = 40f;
            ability.AttackCount = 1;
            ability.Target = AbilityTarget.Single;
            var actor = new CharacterStatus("enemy-actor", "行動者", null, CharacterTeam.Enemy, 10f, BaseAttack, 0f, 100);
            actor.Attack = BuffedAttack;
            var target = new CharacterStatus("p0", "p0", null, CharacterTeam.Player, 10f, 0f, Defense22, 100);
            target.SetCurrentHp(72);

            Assert.IsTrue(condition.IsSatisfied(Context(actor, ability, target)));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(condition);
            UnityEngine.Object.DestroyImmediate(ability);
        }
    }

    // 敵AIの「倒せる」は、新しい式の合計ダメージ(72)が現在HPに届かなければ成立しない(現在HP73)
    [Test]
    public void CanDefeat_新しい式の合計が現在HPに届かなければ成立しない()
    {
        var condition = UnityEngine.ScriptableObject.CreateInstance<CanDefeatConditionDataAsset>();
        var ability = UnityEngine.ScriptableObject.CreateInstance<AbilityDataAsset>();
        try
        {
            ability.Power = 40f;
            ability.AttackCount = 1;
            ability.Target = AbilityTarget.Single;
            var actor = new CharacterStatus("enemy-actor", "行動者", null, CharacterTeam.Enemy, 10f, BaseAttack, 0f, 100);
            actor.Attack = BuffedAttack;
            var target = new CharacterStatus("p0", "p0", null, CharacterTeam.Player, 10f, 0f, Defense22, 100);
            target.SetCurrentHp(73);

            Assert.IsFalse(condition.IsSatisfied(Context(actor, ability, target)));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(condition);
            UnityEngine.Object.DestroyImmediate(ability);
        }
    }
}
