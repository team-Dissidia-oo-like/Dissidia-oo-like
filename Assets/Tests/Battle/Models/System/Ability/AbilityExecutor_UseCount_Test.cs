using NUnit.Framework;

// AbilityExecutor.Execute が、アビリティの残り使用回数を戦闘ごとのAbilityUseManagerで数えることの検証。
// 根拠: Spec-Documents ticket/330 システム/アビリティ実行.md「使用回数」、設計判断/アビリティ実行.md D-204〜D-207
//   - 回数に限りのあるアビリティ(MaxUses>0)は、Executeで1回使うごとに残りが1減り、0で止まる。MaxUses=0は無制限で数えない
//   - 残りは(キャラID, アビリティ)の組で数え、初めて数えるときに最大回数から始める。戦闘ごとにManagerが新しくなる
//   - 回数を減らすのはExecuteの中(モーション完了やヒットを待たない)。ExecuteにAbilityUseManagerを渡さない呼び出しは数えない
//   - すり替わるアビリティは、すり替わり先の回数を数える。敵も同じ仕組みに従う
// 仮定した点は AbilityUseTestFixture の冒頭コメントを参照。
public class AbilityExecutor_UseCount_Test
{
    AbilityUseTestFixture _f;

    [SetUp]
    public void SetUp()
    {
        _f = new AbilityUseTestFixture();
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // ---- 初期値 ----

    // まだ一度も使っていない回数制限ありのアビリティの残りは、最大回数(MaxUses)から始まる
    [Test]
    public void Remaining_まだ使っていなければ最大回数()
    {
        var ability = _f.CreateAbility("疾風斬り", maxUses: 6);

        Assert.AreEqual(6, _f.Remaining(ability));
    }

    // ---- 減算 ----

    // 1回使うごとに残りが1ずつ減り、最後の1回で0になる(3回制限なら 3→2→1→0)
    [TestCase(1, 2)]
    [TestCase(2, 1)]
    [TestCase(3, 0)]
    public void Execute_使うたびに残りが1減る(int times, int expectedRemaining)
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);

        _f.ExecuteTimes(ability, times);

        Assert.AreEqual(expectedRemaining, _f.Remaining(ability));
    }

    // 最大回数が1のアビリティは、1回使うとそれで残りが0になる(下限に最も近い境界)
    [Test]
    public void Execute_最大1回のアビリティは1回で残り0になる()
    {
        var ability = _f.CreateAbility("一回きり", maxUses: 1);

        _f.Execute(ability);

        Assert.AreEqual(0, _f.Remaining(ability));
    }

    // 残りが0になった後にExecuteを重ねても、残りは0のまま止まり負にならない
    [Test]
    public void Execute_残り0以降も残りは0で止まる()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);

        _f.ExecuteTimes(ability, 5);

        Assert.AreEqual(0, _f.Remaining(ability));
    }

    // 残り0のアビリティをExecuteに渡すと、そのまま実行される(足りているかを見るのはメニューと敵AIで、Executeは見ない)
    [Test]
    public void Execute_残り0でも実行自体は行われる()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 1, power: 5f);
        _f.Execute(ability);
        _f.Received = null;

        _f.Execute(ability);

        Assert.IsTrue(_f.Received.HasValue);
        Assert.AreEqual(105, _f.Damage());
    }

    // 回数はExecuteを呼んだ時点で減る(モーションのヒット通知を待たない)
    [Test]
    public void Execute_ヒット通知を待たずにその場で残りが減る()
    {
        var ability = _f.CreateAbility("水刃", maxUses: 6);

        _f.Execute(ability);

        Assert.AreEqual(5, _f.Remaining(ability));
    }

    // ---- 1回の使用 = 1消費 ----

    // 攻撃回数が複数(3ヒット)のアビリティでも、消費は1回の使用につき1
    [Test]
    public void Execute_複数ヒットのアビリティでも消費は1()
    {
        var ability = _f.CreateAbility("連続斬り", maxUses: 5, attackCount: 3);

        _f.Execute(ability);

        Assert.AreEqual(5 - 1, _f.Remaining(ability));
    }

    // 全体攻撃(対象が敵2体)でも、消費は1回の使用につき1
    [Test]
    public void Execute_複数の対象に当たるアビリティでも消費は1()
    {
        var ability = _f.CreateAbility("薙ぎ払い", maxUses: 12, target: AbilityTarget.All);

        _f.Execute(ability);

        Assert.AreEqual(12 - 1, _f.Remaining(ability));
    }

    // ---- 無制限 ----

    // MaxUses=0(無制限)のアビリティは、何度使っても使える状態のまま
    [Test]
    public void Execute_無制限のアビリティは何度使っても使える()
    {
        var ability = _f.CreateAbility("メテオ", maxUses: 0);

        _f.ExecuteTimes(ability, 20);

        Assert.IsTrue(_f.IsUsable(ability));
    }

    // ---- キャラ・アビリティごとの独立 ----

    // 同じアビリティ資産を別の味方が使っても、使用者本人の残りは減らない(残りは(キャラID, アビリティ)の組ごと)
    [Test]
    public void Execute_別のキャラが使っても使用者の残りは減らない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);

        _f.Execute(ability, _f.Ally);

        Assert.AreEqual(3, _f.Remaining(ability, _f.User), "使っていないキャラの残りは最大のまま");
        Assert.AreEqual(2, _f.Remaining(ability, _f.Ally), "使ったキャラの残りだけが減る");
    }

    // 同じキャラが別のアビリティを使っても、もう一方のアビリティの残りは減らない
    [Test]
    public void Execute_別のアビリティを使っても残りは減らない()
    {
        var used = _f.CreateAbility("水刃", maxUses: 6);
        var notUsed = _f.CreateAbility("疾風斬り", maxUses: 6);

        _f.Execute(used);

        Assert.AreEqual(5, _f.Remaining(used));
        Assert.AreEqual(6, _f.Remaining(notUsed));
    }

    // ---- 敵 ----

    // 敵が使用者でも同じ仕組みで残りが減る(チームの分岐を入れない。D-206)
    [Test]
    public void Execute_敵が使っても残りが減る()
    {
        var enemy = _f.Enemies[0];
        var ability = _f.CreateAbility("ブレス", maxUses: 2);

        _f.Execute(ability, enemy);

        Assert.AreEqual(1, _f.Remaining(ability, enemy));
    }

    // 敵が最大回数まで使うと、敵にとっても使えない(IsUsable=false)になる
    [Test]
    public void Execute_敵が使い切ると使えなくなる()
    {
        var enemy = _f.Enemies[0];
        var ability = _f.CreateAbility("ブレス", maxUses: 2);

        _f.ExecuteTimes(ability, 2, enemy);

        Assert.IsFalse(_f.IsUsable(ability, enemy));
    }

    // ---- AbilityUseManagerを渡さない呼び出し ----

    // AbilityUseManagerを渡さないExecuteは数えない。後から同じManagerで見ても残りは最大のまま
    [Test]
    public void Execute_AbilityUseManagerを渡さなければ数えない()
    {
        var ability = _f.CreateAbility("水刃", maxUses: 6);

        _f.Execute(ability, passUseManager: false);

        Assert.AreEqual(6, _f.Remaining(ability));
    }

    // AbilityUseManagerを渡さなくても、Executeは普通に実行される(例外なくモーションが要求される)
    [Test]
    public void Execute_AbilityUseManagerを渡さなくても実行される()
    {
        var ability = _f.CreateAbility("水刃", maxUses: 6);

        Assert.DoesNotThrow(() => _f.Execute(ability, passUseManager: false));
        Assert.IsTrue(_f.Received.HasValue);
    }

    // ---- 戦闘ごと ----

    // 新しい戦闘(新しいAbilityUseManager)では、前の戦闘で使い切ったアビリティも最大から数え直す
    [Test]
    public void Remaining_新しい戦闘では最大から数え直す()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.ExecuteTimes(ability, 3);
        Assert.AreEqual(0, _f.Remaining(ability), "事前条件として使い切っていないとこのテストの意味がないため");

        var nextBattle = new AbilityUseTestFixture();
        try
        {
            Assert.AreEqual(3, nextBattle.Remaining(ability));
        }
        finally
        {
            nextBattle.Dispose();
        }
    }

    // 戦闘不能(HP0)になっても、使った回数は戻らない
    [Test]
    public void Remaining_戦闘不能になっても回数は戻らない()
    {
        var ability = _f.CreateAbility("水刃", maxUses: 6);
        _f.ExecuteTimes(ability, 2);

        _f.User.SetCurrentHp(0);

        Assert.IsFalse(_f.User.IsAlive, "事前条件として戦闘不能になっていること");
        Assert.AreEqual(4, _f.Remaining(ability));
    }

    // ---- すり替わるアビリティ ----

    // 加護でほかのアビリティにすり替わるとき、すり替わり先の回数が減り、すり替え元自身は数えない(D-180・憑依斬)
    [Test]
    public void Execute_すり替わるアビリティはすり替わり先の回数を数える()
    {
        var seiryu = _f.CreateBuff("青龍の加護");
        var resolved = _f.CreateAbility("憑依斬（青龍）", maxUses: 3);
        var variant = UnityEngine.ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>();
        variant.Name = "憑依斬";
        variant.MaxUses = 5;
        variant.Variants = new System.Collections.Generic.List<BuffVariantAbilityDataAsset.Variant>
        {
            new BuffVariantAbilityDataAsset.Variant { RequiredBuff = seiryu, Ability = resolved },
        };
        _f.Created.Add(variant);
        _f.Apply(_f.User, seiryu);

        _f.Execute(variant);

        Assert.AreEqual(2, _f.Remaining(resolved), "すり替わり先が1減る");
        Assert.AreEqual(5, _f.Remaining(variant), "すり替え元は数えない");
    }
}
