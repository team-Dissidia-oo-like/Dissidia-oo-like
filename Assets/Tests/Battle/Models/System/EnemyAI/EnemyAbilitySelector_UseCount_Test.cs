using System.Collections.Generic;
using NUnit.Framework;

// 敵AI(EnemyAbilitySelector)が、使い切ったアビリティを選ばないことの検証。
// 根拠: Spec-Documents ticket/330 設計判断/アビリティ実行.md D-206(判定にチームの分岐を入れず、EnemyAbilitySelectorが
//   既にIsUsableで候補を絞っているので、敵にも回数制限が分岐なしで効く)
// 使用者(敵)・対象(味方)は実在する生存キャラ。残りは本物の AbilityContext + AbilityUseManager 越しに読む。
public class EnemyAbilitySelector_UseCount_Test
{
    AbilityUseTestFixture _f;
    CharacterStatus _enemy;

    [SetUp]
    public void SetUp()
    {
        _f = new AbilityUseTestFixture();
        _enemy = _f.Enemies[0];
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // 先頭の回数制限ありアビリティを使い切ると、使える2番目のアビリティが選ばれる
    [Test]
    public void Select_使い切ったアビリティは選ばれず使えるアビリティが選ばれる()
    {
        var limited = _f.CreateAbility("ブレス", maxUses: 1);
        var unlimited = _f.CreateAbility("かみつく", maxUses: 0);
        _enemy.Abilities = new List<AbilityDataAsset> { limited, unlimited };
        _f.Execute(limited, _enemy);
        Assert.IsFalse(_f.IsUsable(limited, _enemy), "事前条件として使い切っていること");

        var result = new EnemyAbilitySelector(new SystemRandomSource()).Select(_enemy, _f.Characters, _f.Context(_enemy));

        Assert.IsNotNull(result);
        Assert.AreSame(unlimited, result.Ability);
    }

    // まだ残りがある回数制限ありアビリティは、従来どおり候補になる(唯一の候補なら選ばれる)
    [Test]
    public void Select_残りがある回数制限ありアビリティは選ばれる()
    {
        var limited = _f.CreateAbility("ブレス", maxUses: 2);
        _enemy.Abilities = new List<AbilityDataAsset> { limited };
        _f.Execute(limited, _enemy);
        Assert.AreEqual(1, _f.Remaining(limited, _enemy), "事前条件として残りがあること");

        var result = new EnemyAbilitySelector(new SystemRandomSource()).Select(_enemy, _f.Characters, _f.Context(_enemy));

        Assert.IsNotNull(result);
        Assert.AreSame(limited, result.Ability);
    }

    // 持っているアビリティをすべて使い切ると、選べるものが無く null が返る
    [Test]
    public void Select_すべて使い切ると何も選ばれない()
    {
        var limited = _f.CreateAbility("ブレス", maxUses: 1);
        _enemy.Abilities = new List<AbilityDataAsset> { limited };
        _f.Execute(limited, _enemy);

        var result = new EnemyAbilitySelector(new SystemRandomSource()).Select(_enemy, _f.Characters, _f.Context(_enemy));

        Assert.IsNull(result);
    }
}
