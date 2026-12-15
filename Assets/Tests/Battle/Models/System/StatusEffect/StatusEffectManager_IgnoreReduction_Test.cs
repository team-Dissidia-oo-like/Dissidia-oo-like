using System.Collections.Generic;
using NUnit.Framework;

// StatusEffectManager の被ダメージ倍率(ResolveDamageTaken・GetDamageTakenMultiplier)に追加される「軽減を無視する」引数の検証。
// 根拠: Notionチケット#424「グラビティを固定ダメージにする 実装」の実装方針
//   - ResolveDamageTaken: 軽減を無視するかを受け取る引数(既定 false)を追加する。trueのときは、DamageTakenMultiplierが1未満の効果を掛けず、
//     ConsumedにもusedInBatchにも入れない。1以上の効果は今までどおり掛ける
//   - GetDamageTakenMultiplier(予測用): 同じ引数を追加し、trueのときは1未満の効果を掛けない
// 方針から決めきれず、こう仮定した点:
// - 追加する引数は既存の引数の後ろ(3番目)に置かれる bool。名前は方針に無いので、位置で渡す
// 共通の数値: 軽減は気合(0.7倍・1ヒットで解除)と反撃の構え(0.95倍・解除されない)、被ダメージが増える効果は×1.5
public class StatusEffectManager_IgnoreReduction_Test
{
    const float Tolerance = 1e-5f;

    ReductionBattleFixture _f;
    HyoizanDebuffTestAssets _hyoizan;
    CharacterStatus _target; // 効果を持つ側(味方0)
    CharacterStatus _source; // デバフを付ける側(敵0)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _hyoizan = new HyoizanDebuffTestAssets();
        _target = _f.Players[0];
        _source = _f.Enemies[0];
    }

    [TearDown]
    public void TearDown()
    {
        _hyoizan.Dispose();
        _f.Dispose();
    }

    // ---- ResolveDamageTaken(軽減を無視する) ----

    // 解除されない軽減(反撃の構え)は掛けず、倍率は1
    [Test]
    public void ResolveDamageTaken_無視するとき解除されない軽減は掛けない()
    {
        Give(_f.CreateCounterStance());

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, new HashSet<ActiveStatusEffect>(), true);

        Assert.AreEqual(1f, taken.Multiplier, Tolerance);
    }

    // 気合は掛けず、倍率は1
    [Test]
    public void ResolveDamageTaken_無視するとき気合は掛けない()
    {
        Give(_f.CreateFocus());

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, new HashSet<ActiveStatusEffect>(), true);

        Assert.AreEqual(1f, taken.Multiplier, Tolerance);
    }

    // 気合は使わないので、Consumed(当たったときに外す効果)に入らない
    [Test]
    public void ResolveDamageTaken_無視するとき気合をConsumedに入れない()
    {
        Give(_f.CreateFocus());

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, new HashSet<ActiveStatusEffect>(), true);

        Assert.IsEmpty(taken.Consumed);
    }

    // 気合は使わないので、usedInBatch(この計算で使うと数えた軽減)にも入らない
    [Test]
    public void ResolveDamageTaken_無視するとき気合をusedInBatchに入れない()
    {
        Give(_f.CreateFocus());
        var used = new HashSet<ActiveStatusEffect>();

        _f.Manager.ResolveDamageTaken(_target.Id, used, true);

        Assert.IsEmpty(used);
    }

    // 無視して求めた後に、同じusedInBatchで通常どおり求めると、気合はまだ使える(0.7倍になり、Consumedに入る)
    [Test]
    public void ResolveDamageTaken_無視した後の通常の計算では気合が使える()
    {
        Give(_f.CreateFocus());
        var used = new HashSet<ActiveStatusEffect>();
        _f.Manager.ResolveDamageTaken(_target.Id, used, true);

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, used, false);

        Assert.AreEqual(0.7f, taken.Multiplier, Tolerance);
        Assert.AreEqual(1, taken.Consumed.Count);
    }

    // 被ダメージが増える効果(×1.5)は、無視するときも掛ける
    [Test]
    public void ResolveDamageTaken_無視するときも被ダメージが増える効果は掛ける()
    {
        Give(CreateDamageTakenUp(0.5f), _source);

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, new HashSet<ActiveStatusEffect>(), true);

        Assert.AreEqual(1.5f, taken.Multiplier, Tolerance);
    }

    // 増える効果(×1.5)・気合・反撃の構えを全部持っていても、無視するときは増える方だけで1.5
    [Test]
    public void ResolveDamageTaken_無視するとき増える効果だけが掛かる()
    {
        Give(CreateDamageTakenUp(0.5f), _source);
        Give(_f.CreateFocus());
        Give(_f.CreateCounterStance());

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, new HashSet<ActiveStatusEffect>(), true);

        Assert.AreEqual(1.5f, taken.Multiplier, Tolerance);
    }

    // 境界: 倍率がちょうど1の効果(被ダメージ増加率0)は、無視するときも結果を変えない(倍率1)
    [Test]
    public void ResolveDamageTaken_境界_倍率ちょうど1の効果だけなら1()
    {
        Give(CreateDamageTakenUp(0f), _source);

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, new HashSet<ActiveStatusEffect>(), true);

        Assert.AreEqual(1f, taken.Multiplier, Tolerance);
    }

    // ---- ResolveDamageTaken(既定は今までどおり) ----

    // 引数を省略すると今までどおり: 気合を掛け(0.7倍)、Consumedに入れる
    [Test]
    public void ResolveDamageTaken_省略すると今までどおり気合を使う()
    {
        Give(_f.CreateFocus());

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, new HashSet<ActiveStatusEffect>());

        Assert.AreEqual(0.7f, taken.Multiplier, Tolerance);
        Assert.AreEqual(1, taken.Consumed.Count);
    }

    // 引数を省略すると今までどおり: 解除されない軽減(反撃の構え)を掛ける(0.95倍)
    [Test]
    public void ResolveDamageTaken_省略すると今までどおり解除されない軽減を掛ける()
    {
        Give(_f.CreateCounterStance());

        var taken = _f.Manager.ResolveDamageTaken(_target.Id, new HashSet<ActiveStatusEffect>());

        Assert.AreEqual(0.95f, taken.Multiplier, Tolerance);
    }

    // ---- GetDamageTakenMultiplier(予測用) ----

    // 無視するときは、解除されない軽減(反撃の構え)を掛けず1
    [Test]
    public void GetDamageTakenMultiplier_無視するとき解除されない軽減は掛けない()
    {
        Give(_f.CreateCounterStance());

        Assert.AreEqual(1f, _f.Manager.GetDamageTakenMultiplier(_target.Id, false, true), Tolerance);
    }

    // 無視するときは、1ヒットで解除される軽減を含める指定(includeOneHit = true)でも気合を掛けず1
    [Test]
    public void GetDamageTakenMultiplier_無視するときincludeOneHitでも気合は掛けない()
    {
        Give(_f.CreateFocus());

        Assert.AreEqual(1f, _f.Manager.GetDamageTakenMultiplier(_target.Id, true, true), Tolerance);
    }

    // 無視するときも、被ダメージが増える効果(×1.5)は掛ける
    [Test]
    public void GetDamageTakenMultiplier_無視するときも被ダメージが増える効果は掛ける()
    {
        Give(CreateDamageTakenUp(0.5f), _source);
        Give(_f.CreateCounterStance());

        Assert.AreEqual(1.5f, _f.Manager.GetDamageTakenMultiplier(_target.Id, true, true), Tolerance);
    }

    // 予測のために求めても、気合は外れない
    [Test]
    public void GetDamageTakenMultiplier_無視して求めても気合は外れない()
    {
        var focus = _f.CreateFocus();
        Give(focus);

        _f.Manager.GetDamageTakenMultiplier(_target.Id, true, true);

        Assert.IsTrue(_f.Has(_target, focus));
    }

    // 引数を省略すると今までどおり: includeOneHit = true なら気合を掛ける(0.7倍)
    [Test]
    public void GetDamageTakenMultiplier_省略すると今までどおり気合を掛ける()
    {
        Give(_f.CreateFocus());

        Assert.AreEqual(0.7f, _f.Manager.GetDamageTakenMultiplier(_target.Id, true), Tolerance);
    }

    // ---- helpers ----

    // 被ダメージを upRate だけ増やすデバフ(憑依斬のデバフと同じ型。与ダメージ・耐性は変えない)
    HyoizanDebuffDataAsset CreateDamageTakenUp(float upRate) =>
        _hyoizan.Create("被ダメアップ", 0f, upRate, AttributeType.Water, 0f);

    void Give(StatusEffectDataAsset effect, CharacterStatus source = null) =>
        Assert.IsTrue(_f.Manager.TryApply(_target.Id, effect, source ?? _target), $"前提: {effect.Name} が付かなかった");
}
