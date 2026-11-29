using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// CharacterStatus.BaseDefense・BaseSpeed(素の守備力・素早さ)の検証。割合の増減(誇示・追い風・粘性オイルの素早さ)とHPストッパーの防御力倍率の基準になる。
// 根拠: Spec-Documents 設計判断/状態効果/個別効果.md D-285(素の守備力・素早さはCharacterStatusに新しく持たせる)、
//       システム/Battle/状態効果/割合ステータスアップ.md(素の値=キャラクターデータの値)
// 既存のBaseAttack(CharacterStatus_BaseAttack_Test)と同じく、コンストラクタに渡した値が素の値になり、増減で変わらない前提
public class CharacterStatus_BaseDefenseSpeed_Test
{
    static CharacterStatus Create(float speed, float defense) =>
        new CharacterStatus("c0", "キャラ", null, CharacterTeam.Enemy, speed, 130f, defense, 5000);

    // 作った時点の素の守備力は、渡した守備力(キャラクターデータの値)と同じ
    [TestCase(100f)]
    [TestCase(0f)]
    public void BaseDefense_作った時点の守備力と同じ値になる(float defense)
    {
        var character = Create(90f, defense);

        Assert.AreEqual(defense, character.BaseDefense);
    }

    // 守備力を書き換えても(守備力ダウン・HPストッパーの倍率相当)、素の守備力は変わらない
    [Test]
    public void BaseDefense_守備力を書き換えても変わらない()
    {
        var character = Create(90f, 100f);

        character.Defense = 200f;

        Assert.AreEqual(100f, character.BaseDefense);
    }

    // 作った時点の素の素早さは、渡した素早さ(キャラクターデータの値)と同じ
    [TestCase(90f)]
    [TestCase(0f)]
    public void BaseSpeed_作った時点の素早さと同じ値になる(float speed)
    {
        var character = Create(speed, 100f);

        Assert.AreEqual(speed, character.BaseSpeed);
    }

    // 素早さを書き換えても(素早さダウン・追い風相当)、素の素早さは変わらない
    [Test]
    public void BaseSpeed_素早さを書き換えても変わらない()
    {
        var character = Create(90f, 100f);

        character.Speed = 99f;

        Assert.AreEqual(90f, character.BaseSpeed);
    }

    // 守備力ダウン(固定値)が付いても、素の守備力はキャラクターデータの値のまま
    [Test]
    public void BaseDefense_守備力ダウンが付いても変わらない()
    {
        var character = Create(90f, 100f);
        var down = ScriptableObject.CreateInstance<DefenseDownDebuffDataAsset>();
        down.Amount = 20f;

        down.OnApplied(character, null);

        Assert.AreEqual(80f, character.Defense, "前提: 守備力ダウンで守備力が下がっていない");
        Assert.AreEqual(100f, character.BaseDefense);
        Object.DestroyImmediate(down);
    }

    // 戦闘ではキャラクターデータ(EnemyDataAsset)の守備力・素早さが素の値になる
    [Test]
    public void 戦闘ではキャラクターデータの守備力と素早さが素の値になる()
    {
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "トライオン";
        enemyAsset.HP = 5000;
        enemyAsset.Defense = 100f;
        enemyAsset.Speed = 90f;
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        var setup = new BattleSetupData();
        setup.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var enemy = new BattleMemberManager(setup).Characters.First(c => c.Team == CharacterTeam.Enemy);

        Assert.AreEqual(100f, enemy.BaseDefense);
        Assert.AreEqual(90f, enemy.BaseSpeed);
        Object.DestroyImmediate(enemyAsset);
        Object.DestroyImmediate(playerAsset);
    }
}
