using NUnit.Framework;

// StatusEffectManager.GetDamageDealtMultiplier(キャラID) が、持ち主に付いている効果の与ダメージ倍率を掛け合わせて返すことの検証。
// 根拠: Spec-Documents 設計判断/状態効果/個別効果.md D-244(持ち主の効果の倍率を掛け合わせて返す。既定は1。効果は外さない)、
//       システム/状態効果/憑依斬のデバフ.md(与ダメージ・被ダメージの倍率は他の倍率と掛け合わせる)、D-197(被ダメージの倍率は乗算で重ねる)
// 設計書から決めきれず、こう仮定した点:
// - シグネチャは public float GetDamageDealtMultiplier(string characterId)
// - 「掛け合わせる」の確認には、競合相手を設定しない(同時に付けられる)名前違いの HyoizanDebuffDataAsset を2つ使う
public class StatusEffectManager_DamageDealtMultiplier_Test
{
    ReductionBattleFixture _f;
    HyoizanDebuffTestAssets _assets;
    CharacterStatus _holder; // デバフを付けられる敵
    CharacterStatus _other;  // 別の敵
    CharacterStatus _giver;  // 付与者(サムライ)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 2);
        _assets = new HyoizanDebuffTestAssets();
        _holder = _f.Enemies[0];
        _other = _f.Enemies[1];
        _giver = _f.Players[0];
        _f.AssertParticipants(_holder, _other, _giver);
    }

    [TearDown]
    public void TearDown()
    {
        _assets.Dispose();
        _f.Dispose();
    }

    // 効果が何も付いていなければ1
    [Test]
    public void GetDamageDealtMultiplier_効果が無ければ1()
    {
        Assert.AreEqual(1f, _f.Manager.GetDamageDealtMultiplier(_holder.Id));
    }

    // 与ダメージを変えない効果(素のデバフ・気合)だけなら1のまま
    [Test]
    public void GetDamageDealtMultiplier_与ダメージを変えない効果だけなら1()
    {
        _f.Manager.TryApply(_holder.Id, _f.CreateDebuff("素のデバフ"), _giver);
        _f.Manager.TryApply(_holder.Id, _f.CreateFocus(), _holder);

        Assert.AreEqual(1f, _f.Manager.GetDamageDealtMultiplier(_holder.Id));
    }

    // 濡鳥の怨念が付いていれば0.97
    [Test]
    public void GetDamageDealtMultiplier_濡鳥の怨念が付いていれば0点97()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(0.97f, _f.Manager.GetDamageDealtMultiplier(_holder.Id), 0.00001f);
    }

    // 青龍の威圧が付いていれば0.97
    [Test]
    public void GetDamageDealtMultiplier_青龍の威圧が付いていれば0点97()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateSeiryu(), _giver);

        Assert.AreEqual(0.97f, _f.Manager.GetDamageDealtMultiplier(_holder.Id), 0.00001f);
    }

    // 与ダメージ倍率を持つ効果が2つあれば、倍率は掛け合わされる(0.97 × 0.97 = 0.9409)
    [Test]
    public void GetDamageDealtMultiplier_2つの効果の倍率は掛け合わされる()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateNureba("与ダメダウンA"), _giver);
        _f.Manager.TryApply(_holder.Id, _assets.CreateNureba("与ダメダウンB"), _giver);

        Assert.AreEqual(0.97f * 0.97f, _f.Manager.GetDamageDealtMultiplier(_holder.Id), 0.00001f);
    }

    // 倍率を持たない効果が混ざっていても、倍率を持つ効果の値だけが残る
    [Test]
    public void GetDamageDealtMultiplier_倍率を持たない効果が混ざっても変わらない()
    {
        _f.Manager.TryApply(_holder.Id, _f.CreateDebuff("素のデバフ"), _giver);
        _f.Manager.TryApply(_holder.Id, _assets.CreateNureba(), _giver);
        _f.Manager.TryApply(_holder.Id, _f.CreateCounterStance(), _holder);

        Assert.AreEqual(0.97f, _f.Manager.GetDamageDealtMultiplier(_holder.Id), 0.00001f);
    }

    // 倍率は持ち主のものだけ。別のキャラに付いたデバフは関係しない
    [Test]
    public void GetDamageDealtMultiplier_別のキャラの効果は関係しない()
    {
        _f.Manager.TryApply(_other.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(1f, _f.Manager.GetDamageDealtMultiplier(_holder.Id));
    }

    // 付与者(サムライ)の与ダメージ倍率は変わらない(倍率は付けられた側に掛かる)
    [Test]
    public void GetDamageDealtMultiplier_付与者の倍率は変わらない()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(1f, _f.Manager.GetDamageDealtMultiplier(_giver.Id));
    }

    // 解除されると1に戻る
    [Test]
    public void GetDamageDealtMultiplier_解除されると1に戻る()
    {
        var nureba = _assets.CreateNureba();
        _f.Manager.TryApply(_holder.Id, nureba, _giver);

        _f.Manager.TryRemoveEffect(_holder.Id, nureba);

        Assert.AreEqual(1f, _f.Manager.GetDamageDealtMultiplier(_holder.Id));
    }

    // 倍率を読んでも効果は外れない(一回きりの与ダメージ倍率は無い)
    [Test]
    public void GetDamageDealtMultiplier_読んでも効果は外れない()
    {
        var nureba = _assets.CreateNureba();
        _f.Manager.TryApply(_holder.Id, nureba, _giver);

        _f.Manager.GetDamageDealtMultiplier(_holder.Id);
        _f.Manager.GetDamageDealtMultiplier(_holder.Id);

        Assert.IsTrue(_f.Has(_holder, nureba));
    }

    // 持続ターン(4)が切れると1に戻る
    [Test]
    public void GetDamageDealtMultiplier_持続ターンが切れると1に戻る()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateNureba(), _giver);

        for (var i = 0; i < 4; i++)
        {
            _f.TurnManager.EndTurn(_holder);
        }

        Assert.AreEqual(1f, _f.Manager.GetDamageDealtMultiplier(_holder.Id));
    }

    // ---- 被ダメージ倍率(青龍の威圧) ----

    // 青龍の威圧が付いていれば、被ダメージ倍率は1.02
    [Test]
    public void GetDamageTakenMultiplier_青龍の威圧が付いていれば1点02()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateSeiryu(), _giver);

        Assert.AreEqual(1.02f, _f.Manager.GetDamageTakenMultiplier(_holder.Id, includeOneHit: true), 0.00001f);
    }

    // 青龍の威圧の被ダメージ増加は1ヒットで外れる軽減ではないので、一回きりの軽減を含めない読み方でも1.02
    [Test]
    public void GetDamageTakenMultiplier_一回きりを含めなくても青龍の威圧は含まれる()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateSeiryu(), _giver);

        Assert.AreEqual(1.02f, _f.Manager.GetDamageTakenMultiplier(_holder.Id, includeOneHit: false), 0.00001f);
    }

    // 青龍の威圧と反撃の構え(5%軽減)は掛け合わされる(1.02 × 0.95 = 0.969)
    [Test]
    public void GetDamageTakenMultiplier_青龍の威圧と軽減は掛け合わされる()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateSeiryu(), _giver);
        _f.Manager.TryApply(_holder.Id, _f.CreateCounterStance(), _holder);

        Assert.AreEqual(1.02f * 0.95f, _f.Manager.GetDamageTakenMultiplier(_holder.Id, includeOneHit: true), 0.00001f);
    }

    // 濡鳥の怨念は被ダメージ倍率を変えない(1のまま)
    [Test]
    public void GetDamageTakenMultiplier_濡鳥の怨念は被ダメージを変えない()
    {
        _f.Manager.TryApply(_holder.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(1f, _f.Manager.GetDamageTakenMultiplier(_holder.Id, includeOneHit: true), 0.00001f);
    }
}
