using NUnit.Framework;

// 止まっている間だけ敵の防御力を上げる段(HpStopperSettingの防御力倍率。D-284)を検証する。
// 止まった瞬間(CharacterStatus.ApplyDamageでの発動)に「素の防御力×(倍率−1)」を足し、解除の確定で同じ量を引く。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパー.md「ゲームとしての仕様」「気をつける点」、
//       設計判断/敵ギミック/HPストッパー.md D-284、設計判断/状態効果/個別効果.md D-285、ゲームデータ トライオン(Hard)2段目(守備力2倍 100→200)
// 組み立ての前提は HpStopperBattleFixture の冒頭コメントを参照。敵はHP1000・守備力100・止まるHP500
public class HpStopper_DefenseMultiplier_Test
{
    const float Tolerance = 1e-4f;

    HpStopperBattleFixture _f;
    RecordingReleaseCondition _release;

    [SetUp]
    public void SetUp()
    {
        _f = new HpStopperBattleFixture();
        _release = _f.CreateRecorder(false);
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    void BuildSingleStage(float multiplier) =>
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, multiplier, _release));

    // 止まっている段の解除を予約し、確定させる
    void ReleaseCurrentStage()
    {
        _release.Result = true;
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);
        _f.Manager.CommitPendingReleases();
    }

    // 止まる前は、倍率のある段でも防御力は素の値のまま
    [Test]
    public void 止まる前は防御力が変わらない()
    {
        BuildSingleStage(2f);

        _f.Enemy.ApplyDamage(100); // HP900。まだ止まるHPに達していない

        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance);
    }

    // 止まるHPちょうどに達した瞬間に、素の防御力×倍率になる(倍率2で100→200)
    [Test]
    public void 止まるHPちょうどに達すると防御力が倍率ぶん上がる()
    {
        BuildSingleStage(2f);

        _f.Enemy.ApplyDamage(500);

        Assert.AreEqual(200f, _f.Enemy.Defense, Tolerance);
    }

    // 止まるHPを飛び越える一撃(クランプされて止まる)でも、止まった瞬間に防御力が上がる
    [Test]
    public void 止まるHPを越える一撃で止まっても防御力が上がる()
    {
        BuildSingleStage(2f);

        _f.Enemy.ApplyDamage(800);

        Assert.AreEqual(200f, _f.Enemy.Defense, Tolerance);
    }

    // 止まるHPの1つ手前(HP501)では、まだ防御力は上がらない(境界)
    [Test]
    public void 止まるHPの手前では防御力が上がらない()
    {
        BuildSingleStage(2f);

        _f.Enemy.ApplyDamage(499);

        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance);
    }

    // 止まっている間に何度攻撃を受けても、上がるのは1回だけ(二重に足さない)
    [Test]
    public void 止まっている間に何度受けても上がるのは1回だけ()
    {
        BuildSingleStage(2f);
        _f.Enemy.ApplyDamage(600);

        _f.Enemy.ApplyDamage(50);
        _f.Enemy.ApplyDamage(50);

        Assert.AreEqual(200f, _f.Enemy.Defense, Tolerance);
    }

    // 解除が予約されただけの間は、まだ防御力は上がったまま(戻るのは確定した瞬間)
    [Test]
    public void 解除の予約だけでは防御力は戻らない()
    {
        BuildSingleStage(2f);
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        _release.Result = true;

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);

        Assert.IsTrue(_f.Enemy.HpStopper.HasPendingRelease, "前提: 解除が予約されていない");
        Assert.AreEqual(200f, _f.Enemy.Defense, Tolerance);
    }

    // 解除が確定した瞬間に、上げた分が戻って素の防御力になる
    [Test]
    public void 解除が確定すると防御力が元に戻る()
    {
        BuildSingleStage(2f);
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);

        ReleaseCurrentStage();

        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance);
    }

    // 倍率は2以外でも素の防御力に掛ける: 倍率1.5なら100→150
    [Test]
    public void 倍率が小数でも素の防御力に掛けた値になる()
    {
        BuildSingleStage(1.5f);

        _f.Enemy.ApplyDamage(600);

        Assert.AreEqual(150f, _f.Enemy.Defense, Tolerance);
    }

    // 倍率1の段は、止まっても防御力が変わらない
    [Test]
    public void 倍率1の段は止まっても防御力が変わらない()
    {
        BuildSingleStage(1f);

        _f.Enemy.ApplyDamage(600);

        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance);
    }

    // 倍率を指定しない段(ゲームデータの「—」の段)は、止まっても防御力が変わらない
    [Test]
    public void 倍率を指定しない段は止まっても防御力が変わらない()
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _release));

        _f.Enemy.ApplyDamage(600);

        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance);
    }

    // 上げ幅は今の値ではなく素の防御力で決まる: 止まる前に守備力ダウン(−20)で80になっていても、+100(素の100×(2−1))で180
    [Test]
    public void 上げ幅は今の防御力ではなく素の防御力で決まる()
    {
        BuildSingleStage(2f);
        var down = _f.CreateEffect<DefenseDownDebuffDataAsset>("守備力ダウン");
        down.Amount = 20f;
        down.OnApplied(_f.Enemy, null);

        _f.Enemy.ApplyDamage(600);

        Assert.AreEqual(180f, _f.Enemy.Defense, Tolerance);
    }

    // 止まっている間に付いた守備力ダウンは、解除の確定後もそのまま残る(200→180→確定で80)
    [Test]
    public void 止まっている間に付いた守備力ダウンは確定後も残る()
    {
        BuildSingleStage(2f);
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        var down = _f.CreateEffect<DefenseDownDebuffDataAsset>("守備力ダウン");
        down.Amount = 20f;
        down.OnApplied(_f.Enemy, null);

        ReleaseCurrentStage();

        Assert.AreEqual(80f, _f.Enemy.Defense, Tolerance);
    }

    // 止まっている間に付いた守備力ダウンが確定後に外れると、素の防御力に戻る(足し引きの量がずれない)
    [Test]
    public void 止まっている間に付いた守備力ダウンが確定後に外れると素の値に戻る()
    {
        BuildSingleStage(2f);
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        var down = _f.CreateEffect<DefenseDownDebuffDataAsset>("守備力ダウン");
        down.Amount = 20f;
        down.OnApplied(_f.Enemy, null);
        ReleaseCurrentStage();

        down.OnRemoved(_f.Enemy, null);

        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance);
    }

    // 段ごとの倍率: 1段目(倍率2)の確定で素の値に戻り、2段目(倍率なし)で止まっても上がらない(トライオンHardの2段目→3段目相当)
    [Test]
    public void 次の段が倍率なしなら次の段で止まっても上がらない()
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, 2f, _release), HpStopperBattleFixture.Stage(250, _f.CreateRecorder(false)));
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        ReleaseCurrentStage();

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 300); // 2段目で止める

        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance);
    }

    // 段ごとの倍率: 1段目(倍率なし)の後、2段目(倍率2)で止まった瞬間に上がる(トライオンHardの1段目→2段目相当)
    [Test]
    public void 前の段が倍率なしでも次の段の倍率で上がる()
    {
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _release), HpStopperBattleFixture.Stage(250, 2f, _f.CreateRecorder(false)));
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);
        ReleaseCurrentStage();
        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance, "前提: 倍率なしの段の確定で防御力が変わった");

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 300);

        Assert.AreEqual(200f, _f.Enemy.Defense, Tolerance);
    }

    // 最後の段の解除が確定して段が無くなっても、上げた分は戻る
    [Test]
    public void 最後の段の解除が確定しても防御力が元に戻る()
    {
        BuildSingleStage(2f);
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);

        ReleaseCurrentStage();

        Assert.IsNull(_f.Enemy.HpStopper, "前提: 1段だけなので確定後は段が無くなる");
        Assert.AreEqual(100f, _f.Enemy.Defense, Tolerance);
    }

    // 防御力を変えるのはストッパーの持ち主だけ: プレイヤーの防御力は変わらない
    [Test]
    public void 持ち主以外の防御力は変わらない()
    {
        BuildSingleStage(2f);
        var playerDefense = _f.Player.Defense;

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);

        Assert.AreEqual(playerDefense, _f.Player.Defense, Tolerance);
    }
}
