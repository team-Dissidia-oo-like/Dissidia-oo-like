using NUnit.Framework;

// ExChargeManager の、開始時の残量・行動での加算・EX使用での0リセット・満タンで止まること・チャージの要らないアビリティの扱いの検証。
// 根拠: Spec-Documents main システム/EXチャージ.md「ゲームとしての仕様」「気をつける点」、設計判断/EXチャージ.md D-259・D-260・D-262・D-263
//   - 戦闘開始時は必要量の半分(50%)から始まる。初めて読んだときに必要量×開始時の割合で始まる(戦闘開始時の登録は無い)。戦闘をまたいで持ち越さない
//   - EX以外のアビリティを使うたびに、そのキャラのチャージを持つアビリティすべてに +20。EXを使うと0に戻る。必要量を超えた分は捨てる
//   - 残量は(キャラID, アビリティのインスタンス)の組で持つ
// 被ダメージでの加算は ExChargeManager_DamageCharge_Test、設定値の反映は ExChargeManager_Settings_Test。
// 仮定したシグネチャは ExChargeTestFixture の冒頭コメント参照。
public class ExChargeManager_Test
{
    ExChargeTestFixture _f;
    AbilityDataAsset _ex;
    AbilityDataAsset _normal;
    CharacterStatus _user;

    [SetUp]
    public void SetUp()
    {
        _f = new ExChargeTestFixture();
        _ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _normal = _f.CreateAbility("斬撃", chargeRequired: 0);
        _user = _f.CreateCharacter("player", 100, CharacterTeam.Player, _normal, _ex);
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // ---- 開始時の残量 ----

    // 一度も増減していないEXの残量は、必要量の半分(100→50)から始まる
    [Test]
    public void GetCharge_初めて読むと必要量の半分から始まる()
    {
        Assert.AreEqual(50, _f.Charge(_user, _ex));
    }

    // 必要量が違うEXでも、その必要量の半分から始まる(必要量はアビリティごと)
    [Test]
    public void GetCharge_必要量の違うEXはその必要量の半分から始まる()
    {
        var ex = _f.CreateAbility("EX-大技", chargeRequired: 200);

        Assert.AreEqual(100, _f.Charge(_user, ex));
    }

    // 何度読んでも残量は変わらない(読むだけで増減しない)
    [Test]
    public void GetCharge_繰り返し読んでも残量は変わらない()
    {
        _f.Charge(_user, _ex);
        _f.Charge(_user, _ex);

        Assert.AreEqual(50, _f.Charge(_user, _ex));
    }

    // 戦闘をまたいで持ち越さない: 次の戦闘(新しいExChargeManager)では、前の戦闘で溜めた量に関係なく半分から始まる
    [Test]
    public void GetCharge_次の戦闘では溜めた量を持ち越さず半分から始まる()
    {
        _f.UseTimes(_user, _normal, 2);
        Assert.AreEqual(90, _f.Charge(_user, _ex), "事前条件として前の戦闘で溜まっていること");

        var nextBattle = new ExChargeTestFixture();
        try
        {
            Assert.AreEqual(50, nextBattle.Manager.GetCharge(_user.Id, _ex));
        }
        finally
        {
            nextBattle.Dispose();
        }
    }

    // ---- チャージの要らないアビリティ ----

    // チャージの要らない(ChargeRequired=0)アビリティは残量を持たない(null)
    [Test]
    public void GetCharge_チャージの要らないアビリティはnull()
    {
        Assert.IsNull(_f.Charge(_user, _normal));
    }

    // チャージの要らないアビリティは、行動を重ねても残量を持たないまま
    [Test]
    public void GetCharge_チャージの要らないアビリティは使った後もnull()
    {
        _f.UseTimes(_user, _normal, 3);

        Assert.IsNull(_f.Charge(_user, _normal));
    }

    // ---- 行動での加算 ----

    // EX以外のアビリティを1回使うと、EXのチャージが +20 される(50→70)
    [Test]
    public void NotifyAbilityUsed_EX以外を使うとEXのチャージが20増える()
    {
        _f.Manager.NotifyAbilityUsed(_user, _normal);

        Assert.AreEqual(70, _f.Charge(_user, _ex));
    }

    // 1回の通知で増えるのは1回分だけ(二重に足されない)。2回使えば2回分(50→90)
    [Test]
    public void NotifyAbilityUsed_2回使うと2回分だけ増える()
    {
        _f.UseTimes(_user, _normal, 2);

        Assert.AreEqual(90, _f.Charge(_user, _ex));
    }

    // 行動のチャージは、そのキャラのチャージを持つアビリティすべてに足される
    [Test]
    public void NotifyAbilityUsed_チャージを持つアビリティすべてに足される()
    {
        var ex2 = _f.CreateAbility("EX-メテオ", chargeRequired: 100);
        _user.Abilities.Add(ex2);

        _f.Manager.NotifyAbilityUsed(_user, _normal);

        Assert.AreEqual(70, _f.Charge(_user, _ex));
        Assert.AreEqual(70, _f.Charge(_user, ex2));
    }

    // 行動のチャージは使ったキャラだけに足され、他のキャラの同じEXには足されない
    [Test]
    public void NotifyAbilityUsed_他のキャラのチャージは増えない()
    {
        var other = _f.CreateCharacter("ally", 100, CharacterTeam.Player, _normal, _ex);

        _f.Manager.NotifyAbilityUsed(_user, _normal);

        Assert.AreEqual(50, _f.Charge(other, _ex));
    }

    // 敵も同じ仕組みで、EX以外を使えば敵のEXのチャージが溜まる(仕組みは敵にも効く)
    [Test]
    public void NotifyAbilityUsed_敵がEX以外を使うと敵のEXのチャージが増える()
    {
        var enemy = _f.CreateCharacter("enemy", 100, CharacterTeam.Enemy, _normal, _ex);

        _f.Manager.NotifyAbilityUsed(enemy, _normal);

        Assert.AreEqual(70, _f.Charge(enemy, _ex));
    }

    // EXを持たないキャラがEX以外を使っても、例外にならず何も起きない(チャージを持つアビリティが0件)
    [Test]
    public void NotifyAbilityUsed_EXを持たないキャラが使っても例外にならない()
    {
        var noEx = _f.CreateCharacter("noEx", 100, CharacterTeam.Player, _normal);

        Assert.DoesNotThrow(() => _f.Manager.NotifyAbilityUsed(noEx, _normal));
        Assert.IsNull(_f.Charge(noEx, _normal));
    }

    // ---- 満タンで止まる ----

    // ちょうど必要量に届く(必要量80のEXで 40→60→80)と、必要量ちょうどになる(超えた分を捨てる境界の手前)
    [Test]
    public void NotifyAbilityUsed_ちょうど必要量に届くと必要量になる()
    {
        var ex80 = _f.CreateAbility("EX-小技", chargeRequired: 80);
        _user.Abilities.Add(ex80);

        _f.UseTimes(_user, _normal, 2);

        Assert.AreEqual(80, _f.Charge(_user, ex80));
    }

    // 満タンの後も行動を重ねて、必要量を超えない
    [Test]
    public void NotifyAbilityUsed_満タンの後に使っても必要量のまま()
    {
        _f.UseTimes(_user, _normal, 10);

        Assert.AreEqual(100, _f.Charge(_user, _ex));
    }

    // 満タンの1つ手前(90)から +20 しても必要量(100)で止まる
    [Test]
    public void NotifyAbilityUsed_満タン手前から足しても必要量で止まる()
    {
        _f.UseTimes(_user, _normal, 2);
        Assert.AreEqual(90, _f.Charge(_user, _ex), "事前条件として90になっていること");

        _f.Manager.NotifyAbilityUsed(_user, _normal);

        Assert.AreEqual(100, _f.Charge(_user, _ex));
    }

    // ---- EX使用での0リセット ----

    // 満タンのEXを使うと0に戻る
    [Test]
    public void NotifyAbilityUsed_EXを使うと0に戻る()
    {
        _f.UseTimes(_user, _normal, 3);
        Assert.AreEqual(100, _f.Charge(_user, _ex), "事前条件として満タンであること");

        _f.Manager.NotifyAbilityUsed(_user, _ex);

        Assert.AreEqual(0, _f.Charge(_user, _ex));
    }

    // 0に戻った後は「初めて読む」扱いに戻らず、0から溜め直す(次の行動で20)
    [Test]
    public void NotifyAbilityUsed_0に戻った後は0から溜め直す()
    {
        _f.UseTimes(_user, _normal, 3);
        _f.Manager.NotifyAbilityUsed(_user, _ex);

        _f.Manager.NotifyAbilityUsed(_user, _normal);

        Assert.AreEqual(20, _f.Charge(_user, _ex));
    }

    // EXを使った手番では溜まらない: 使ったEX自体が行動のぶんで増えて0より大きくなることはない
    [Test]
    public void NotifyAbilityUsed_EXを使った手番ではそのEXに行動のぶんが足されない()
    {
        _f.UseTimes(_user, _normal, 3);

        _f.Manager.NotifyAbilityUsed(_user, _ex);

        Assert.AreEqual(0, _f.Charge(_user, _ex));
    }

    // EXを使った手番では溜まらない: 同じキャラの別のEXにも行動のぶんは足されない
    [Test]
    public void NotifyAbilityUsed_EXを使った手番では別のEXも増えない()
    {
        var ex2 = _f.CreateAbility("EX-メテオ", chargeRequired: 100);
        _user.Abilities.Add(ex2);
        Assert.AreEqual(50, _f.Charge(_user, ex2), "事前条件として別のEXは50であること");

        _f.Manager.NotifyAbilityUsed(_user, _ex);

        // 使っていない別のEXを0に戻すかどうかは設計書から読み取れないため、増えていないことだけを確かめる
        Assert.LessOrEqual(_f.Charge(_user, ex2).Value, 50);
    }

    // EXのリセットは使ったキャラだけで、他のキャラの同じEXの残量は変わらない
    [Test]
    public void NotifyAbilityUsed_EXのリセットは他のキャラに及ばない()
    {
        var other = _f.CreateCharacter("ally", 100, CharacterTeam.Player, _normal, _ex);
        _f.UseTimes(other, _normal, 1);

        _f.Manager.NotifyAbilityUsed(_user, _ex);

        Assert.AreEqual(70, _f.Charge(other, _ex));
    }

    // ---- すり替わるアビリティ(D-263) ----

    // すり替わるEX(憑依斬)を使ったと元のアビリティで通知されると、元のアビリティのチャージが0に戻る
    [Test]
    public void NotifyAbilityUsed_すり替わるEXの元のアビリティを使うと0に戻る()
    {
        var hyoizan = UnityEngine.ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>();
        hyoizan.Name = "憑依斬";
        hyoizan.ChargeRequired = 100;
        _f.Created.Add(hyoizan);
        _user.Abilities.Add(hyoizan);
        _f.UseTimes(_user, _normal, 3);
        Assert.AreEqual(100, _f.Charge(_user, hyoizan), "事前条件として満タンであること");

        _f.Manager.NotifyAbilityUsed(_user, hyoizan);

        Assert.AreEqual(0, _f.Charge(_user, hyoizan));
    }

    // すり替わり先(ChargeRequired=0)は残量を持たない。チャージは一覧に並ぶ元のアビリティだけが持つ
    [Test]
    public void GetCharge_すり替わり先は残量を持たない()
    {
        var variant = _f.CreateAbility("憑依斬(青龍)", chargeRequired: 0);
        var hyoizan = UnityEngine.ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>();
        hyoizan.Name = "憑依斬";
        hyoizan.ChargeRequired = 100;
        hyoizan.Variants.Add(new BuffVariantAbilityDataAsset.Variant { Ability = variant });
        _f.Created.Add(hyoizan);
        _user.Abilities.Add(hyoizan);

        _f.Manager.NotifyAbilityUsed(_user, _normal);

        Assert.AreEqual(70, _f.Charge(_user, hyoizan));
        Assert.IsNull(_f.Charge(_user, variant));
    }
}
