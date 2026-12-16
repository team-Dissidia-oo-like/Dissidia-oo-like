using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// 味方6体の通常攻撃(使用回数を消費しないアビリティ)の実アセットが、方針どおりの値・登録・モーションになっていることと、
// 使用回数・大地の魔力・EXチャージの中で方針どおりに働くことの検証。
// 根拠: チケット#418本文「実装方針」(ボルテージャーの型・威力は、変更した#420本文「実装方針」。段階ごとの値はVoltagerNormalAttackAssets_Test)
// アセットの読み込みのみで、書き換えは行わない。
//
// 決め方:
// - どのPlayerDataAssetがどのキャラかは、既存の3つのアビリティが置かれているフォルダ(Players/<キャラ>)で決める
// - 「残り回数は減らない」は、GetSelfRemainingUsesの値が使う前と変わらないこと(無制限なのでnullのまま)とする
// - ダメージは期待値を直接書かず、通常攻撃と同じ威力の技を同じ条件で使った値と比べる
public class NormalAttackAssets_Test
{
    const string Players = "Assets/Project/Addressable/BattleData/Abilities/Players/";
    const string PlayerData = "Assets/Project/Addressable/CharacterData/Player/";
    const string AddressableRoot = "Assets/Project/Addressable";
    const string EarthPowerPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/大地の魔力.asset";
    const string ExChargeSettingsPath = "Assets/Project/Addressable/BattleData/ExChargeSettings.asset";
    const string MotionStateName = "NormalAttack";

    // キャラ(アビリティのフォルダ名)と、そのキャラのPlayerDataAsset
    static readonly Dictionary<string, string> PlayerDataNames = new()
    {
        { "Knight", "PlayerData 3" },
        { "Samurai", "PlayerData" },
        { "Voltager", "PlayerData 5" },
        { "Thief", "PlayerData 2" },
        { "Mage", "PlayerData 1" },
        { "HealMage", "PlayerData 4" },
    };

    static IEnumerable<string> Characters => PlayerDataNames.Keys;

    readonly List<AbilityUseTestFixture> _battles = new();

    [TearDown]
    public void TearDown()
    {
        foreach (var battle in _battles) battle.Dispose();
        _battles.Clear();
    }

    // ---- 前提 ----

    // 前提: 検証する6体が、Addressableにいる味方の全員である(漏れているキャラがいない)
    [Test]
    public void 前提_検証する6体が味方の全員である()
    {
        var actual = AssetDatabase.FindAssets("t:PlayerDataAsset", new[] { PlayerData.TrimEnd('/') })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .ToList();

        CollectionAssert.AreEquivalent(PlayerDataNames.Values.Select(n => $"{PlayerData}{n}.asset"), actual);
    }

    // ---- アセットの値 ----

    // 通常攻撃が、ボルテージャーはVoltageTieredAbilityDataAsset、他の5体は派生型ではないAbilityDataAssetとして所定のパスにある
    [TestCase("Knight", typeof(AbilityDataAsset))]
    [TestCase("Samurai", typeof(AbilityDataAsset))]
    [TestCase("Voltager", typeof(VoltageTieredAbilityDataAsset))]
    [TestCase("Thief", typeof(AbilityDataAsset))]
    [TestCase("Mage", typeof(AbilityDataAsset))]
    [TestCase("HealMage", typeof(AbilityDataAsset))]
    public void 通常攻撃のアセットがキャラごとの型で所定のパスにある(string character, System.Type expected)
    {
        Assert.AreEqual(expected, LoadNormalAttack(character).GetType());
    }

    // 表示名は「通常攻撃」
    [TestCaseSource(nameof(Characters))]
    public void Name_通常攻撃である(string character)
    {
        Assert.AreEqual("通常攻撃", LoadNormalAttack(character).Name);
    }

    // 使用回数は無制限(MaxUses=0)
    [TestCaseSource(nameof(Characters))]
    public void MaxUses_無制限の0である(string character)
    {
        Assert.AreEqual(0, LoadNormalAttack(character).MaxUses);
    }

    // チャージ無し(ChargeRequired=0。EXとして扱われない)
    [TestCaseSource(nameof(Characters))]
    public void ChargeRequired_チャージ無しの0である(string character)
    {
        Assert.AreEqual(0, LoadNormalAttack(character).ChargeRequired);
    }

    // 威力は、ボルテージャーは1発30、他の5体は50
    [TestCase("Knight", 50f)]
    [TestCase("Samurai", 50f)]
    [TestCase("Voltager", 30f)]
    [TestCase("Thief", 50f)]
    [TestCase("Mage", 50f)]
    [TestCase("HealMage", 50f)]
    public void Power_キャラごとの威力である(string character, float expected)
    {
        Assert.AreEqual(expected, LoadNormalAttack(character).Power, 0.0001f);
    }

    // 攻撃回数は1
    [TestCaseSource(nameof(Characters))]
    public void AttackCount_1である(string character)
    {
        Assert.AreEqual(1, LoadNormalAttack(character).AttackCount);
    }

    // 攻撃タイプはキャラごとに、近接(ナイト・サムライ・ボルテージャー)/遠隔(シーフ)/魔法(魔導士・ヒールメイジ)
    [TestCase("Knight", AttackType.Melee)]
    [TestCase("Samurai", AttackType.Melee)]
    [TestCase("Voltager", AttackType.Melee)]
    [TestCase("Thief", AttackType.Ranged)]
    [TestCase("Mage", AttackType.Magic)]
    [TestCase("HealMage", AttackType.Magic)]
    public void AttackType_キャラごとの攻撃タイプである(string character, AttackType expected)
    {
        Assert.AreEqual(expected, LoadNormalAttack(character).AttackType);
    }

    // 属性は無
    [TestCaseSource(nameof(Characters))]
    public void Attribute_無である(string character)
    {
        Assert.AreEqual(AttributeType.None, LoadNormalAttack(character).Attribute);
    }

    // 対象は敵単体
    [TestCaseSource(nameof(Characters))]
    public void Target_敵単体である(string character)
    {
        Assert.AreEqual(AbilityTarget.Single, LoadNormalAttack(character).Target);
    }

    // 行動負荷は通常
    [TestCaseSource(nameof(Characters))]
    public void ActionLoad_通常である(string character)
    {
        Assert.AreEqual(ActionLoad.Normal, LoadNormalAttack(character).ActionLoad);
    }

    // 効果はダメージ(回復ではない)
    [TestCaseSource(nameof(Characters))]
    public void EffectType_ダメージである(string character)
    {
        Assert.AreEqual(AbilityEffectType.Damage, LoadNormalAttack(character).EffectType);
    }

    // バフを付与しない
    [TestCaseSource(nameof(Characters))]
    public void TriggeredBuffs_空である(string character)
    {
        CollectionAssert.IsEmpty(LoadNormalAttack(character).TriggeredBuffs ?? new BuffDataAsset[0]);
    }

    // デバフを付与しない
    [TestCaseSource(nameof(Characters))]
    public void TriggeredDebuffs_空である(string character)
    {
        CollectionAssert.IsEmpty(LoadNormalAttack(character).TriggeredDebuffs ?? new DebuffDataAsset[0]);
    }

    // 使うのに必要なバフが無い
    [TestCaseSource(nameof(Characters))]
    public void RequiredBuffs_空である(string character)
    {
        CollectionAssert.IsEmpty(LoadNormalAttack(character).RequiredBuffs ?? new BuffDataAsset[0]);
    }

    // 再生するステート名は「NormalAttack」
    [TestCaseSource(nameof(Characters))]
    public void MotionStateName_NormalAttackである(string character)
    {
        Assert.AreEqual(MotionStateName, LoadNormalAttack(character).MotionStateName);
    }

    // Idが空でない
    [TestCaseSource(nameof(Characters))]
    public void Id_空でない(string character)
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(LoadNormalAttack(character).Id));
    }

    // Idが、Addressable配下の他のどのアビリティとも重複しない(アセットを複製したときのId引き継ぎを検出する)
    [TestCaseSource(nameof(Characters))]
    public void Id_他のアビリティと重複しない(string character)
    {
        var normalAttack = LoadNormalAttack(character);

        var duplicated = AssetDatabase.FindAssets("t:AbilityDataAsset", new[] { AddressableRoot })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .Where(path => path != NormalAttackPath(character))
            .Where(path => AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(path).Id == normalAttack.Id)
            .ToList();

        CollectionAssert.IsEmpty(duplicated);
    }

    // 詳細説明文が空でない
    [TestCaseSource(nameof(Characters))]
    public void Description_空でない(string character)
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(LoadNormalAttack(character).Description));
    }

    // ---- PlayerDataAssetへの登録 ----

    // Abilitiesは、先頭がそのキャラの通常攻撃、その後ろが既存の3つ(順序は元のまま)の合計4つである
    [TestCase("Knight", "1-回転斬り", "2-兜割り", "EX-サイクロン")]
    [TestCase("Samurai", "1-疾風斬り", "2-水刃", "EX-憑依斬")]
    [TestCase("Voltager", "薙ぎ払い（可変）", "連続切り（可変）", "EX-グラビティ")]
    [TestCase("Thief", "1-スティールショット", "2-アクアバレット", "EX-ミラージュスワップ")]
    [TestCase("Mage", "1-サンダークレイモア", "2-アースクエイク", "EX-メテオ")]
    [TestCase("HealMage", "1-癒しの風", "2-ホワイトレーザー", "EX-聖なる祈り")]
    public void Abilities_先頭が通常攻撃で既存の3つが元の順序で続く(string character, string first, string second, string ex)
    {
        var expected = new[] { "通常攻撃", first, second, ex }.Select(name => $"{Players}{character}/{name}.asset").ToList();

        CollectionAssert.AreEqual(expected, LoadPlayer(character).Abilities.Select(AssetDatabase.GetAssetPath).ToList());
    }

    // ---- 使用回数 ----

    // 回数に限りのある技の残りがすべて0でも、通常攻撃は使える
    [TestCaseSource(nameof(Characters))]
    public void 使用回数_他の技の残りがすべて0でも通常攻撃は使える(string character)
    {
        var battle = CreateBattle(character);
        var limited = battle.User.Abilities.Where(a => a.MaxUses > 0).ToList();
        Assert.IsNotEmpty(limited, "回数に限りのある技が無いとこのテストの意味がないため");
        foreach (var ability in limited)
        {
            for (var i = 0; i < ability.MaxUses; i++) battle.UseManager.Consume(battle.User.Id, ability);
            Assert.AreEqual(0, battle.Remaining(ability), "事前条件として残りが0であること");
            Assert.IsFalse(battle.IsUsable(ability), "事前条件として使えないこと");
        }

        Assert.IsTrue(battle.IsUsable(LoadNormalAttack(character)));
    }

    // 何度使っても(1回・多数回)、通常攻撃の残り回数は使う前と変わらない
    [Test]
    public void 使用回数_何度使っても残り回数は減らない(
        [ValueSource(nameof(Characters))] string character, [Values(1, 100)] int times)
    {
        var battle = CreateBattle(character);
        var normalAttack = LoadNormalAttack(character);
        var before = battle.Remaining(normalAttack);

        battle.ExecuteTimes(normalAttack, times);

        Assert.AreEqual(before, battle.Remaining(normalAttack));
    }

    // 何度使った後でも、通常攻撃は使える
    [TestCaseSource(nameof(Characters))]
    public void 使用回数_何度使った後でも使える(string character)
    {
        var battle = CreateBattle(character);
        var normalAttack = LoadNormalAttack(character);

        battle.ExecuteTimes(normalAttack, 100);

        Assert.IsTrue(battle.IsUsable(normalAttack));
    }

    // 通常攻撃を使っても、他の技の残り回数は減らない
    [TestCaseSource(nameof(Characters))]
    public void 使用回数_通常攻撃を使っても他の技の残り回数は減らない(string character)
    {
        var battle = CreateBattle(character);
        var normalAttack = LoadNormalAttack(character);
        var others = battle.User.Abilities.Where(a => a.MaxUses > 0).ToList();
        Assert.IsNotEmpty(others, "回数に限りのある技が無いとこのテストの意味がないため");
        var before = others.Select(a => battle.Remaining(a)).ToList();

        battle.Execute(normalAttack);

        CollectionAssert.AreEqual(before, others.Select(a => battle.Remaining(a)).ToList());
    }

    // ---- 大地の魔力 ----

    // 大地の魔力が付いていると、通常攻撃のダメージが付いていないときより大きい
    [TestCaseSource(nameof(Characters))]
    public void 大地の魔力_付いていると通常攻撃のダメージが増える(string character)
    {
        var normalAttack = LoadNormalAttack(character);
        var battle = CreateBattle(character);
        battle.Execute(normalAttack);
        var without = battle.Damage();

        battle.Apply(battle.User, LoadEarthPower());
        battle.Execute(normalAttack);

        Assert.Greater(battle.Damage(), without);
    }

    // 大地の魔力が付いているときのダメージは、同じ威力の(回数に限りのある)他の技と同じになる(同じ倍率が掛かる)
    [TestCaseSource(nameof(Characters))]
    public void 大地の魔力_ダメージの増え方が同じ威力の他の技と同じ(string character)
    {
        var normalAttack = LoadNormalAttack(character);
        var battle = CreateBattle(character);
        var other = battle.CreateAbility("他の技", maxUses: 3, power: normalAttack.Power);
        battle.Apply(battle.User, LoadEarthPower());
        battle.Execute(other);
        var otherDamage = battle.Damage();

        battle.Apply(battle.User, LoadEarthPower());
        battle.Execute(normalAttack);

        Assert.AreEqual(otherDamage, battle.Damage());
    }

    // 通常攻撃を使うと大地の魔力が解除される
    [TestCaseSource(nameof(Characters))]
    public void 大地の魔力_通常攻撃を使うと解除される(string character)
    {
        var earthPower = LoadEarthPower();
        var battle = CreateBattle(character);
        battle.Apply(battle.User, earthPower);

        battle.Execute(LoadNormalAttack(character));

        Assert.IsFalse(battle.HasEffect(battle.User, earthPower));
    }

    // 解除された後の2回目の通常攻撃のダメージは、大地の魔力が付いていないときに戻る
    [TestCaseSource(nameof(Characters))]
    public void 大地の魔力_2回目の通常攻撃のダメージは元に戻る(string character)
    {
        var normalAttack = LoadNormalAttack(character);
        var battle = CreateBattle(character);
        battle.Execute(normalAttack);
        var without = battle.Damage();
        battle.Apply(battle.User, LoadEarthPower());
        battle.Execute(normalAttack);

        battle.Execute(normalAttack);

        Assert.AreEqual(without, battle.Damage());
    }

    // ---- EXチャージ ----

    // 通常攻撃を使うと、使ったキャラのEXのチャージが行動ぶん増える(上限に届かない範囲)
    [TestCaseSource(nameof(Characters))]
    public void EXチャージ_通常攻撃を使うと行動ぶん増える(string character)
    {
        var settings = LoadExChargeSettings();

        Assert.AreEqual(settings.ActionCharge, ChargeGain(character, LoadNormalAttack(character), settings));
    }

    // 通常攻撃で増えるEXのチャージの量が、そのキャラの他の(EX以外の)技と同じである
    [TestCaseSource(nameof(Characters))]
    public void EXチャージ_増える量が他の技と同じ(string character)
    {
        var settings = LoadExChargeSettings();
        var other = LoadPlayer(character).Abilities.First(a => a.ChargeRequired == 0 && a.MaxUses > 0);

        Assert.AreEqual(ChargeGain(character, other, settings), ChargeGain(character, LoadNormalAttack(character), settings));
    }

    // ---- モーション ----

    // モデルのAnimator(実行時にモーションを再生するもの)に「NormalAttack」のステートがある
    [TestCaseSource(nameof(Characters))]
    public void モーション_NormalAttackのステートがある(string character)
    {
        Assert.IsNotNull(ResolveState(character));
    }

    // 「NormalAttack」のステートのモーションがアニメーションクリップである
    [TestCaseSource(nameof(Characters))]
    public void モーション_ステートのモーションがクリップである(string character)
    {
        Assert.IsNotNull(ResolveClip(character));
    }

    // クリップのOnHitイベントの数が、通常攻撃のAttackCountと一致する
    [TestCaseSource(nameof(Characters))]
    public void モーション_OnHitの数がAttackCountと一致する(string character)
    {
        Assert.AreEqual(LoadNormalAttack(character).AttackCount, CountEvents(character, nameof(AbilityMotion_ChildView.OnHit)));
    }

    // クリップのOnMotionEndイベントが1つだけある
    [TestCaseSource(nameof(Characters))]
    public void モーション_OnMotionEndが1つある(string character)
    {
        Assert.AreEqual(1, CountEvents(character, nameof(AbilityMotion_ChildView.OnMotionEnd)));
    }

    // ---- helpers ----

    static string NormalAttackPath(string character) => $"{Players}{character}/通常攻撃.asset";

    static AbilityDataAsset LoadNormalAttack(string character) => Load<AbilityDataAsset>(NormalAttackPath(character));

    static PlayerDataAsset LoadPlayer(string character) => Load<PlayerDataAsset>($"{PlayerData}{PlayerDataNames[character]}.asset");

    static NextAbilityBuffDataAsset LoadEarthPower() => Load<NextAbilityBuffDataAsset>(EarthPowerPath);

    static ExChargeSettingsDataAsset LoadExChargeSettings() => Load<ExChargeSettingsDataAsset>(ExChargeSettingsPath);

    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        Assert.IsNotNull(asset, $"アセットが読み込めない: {path}");
        return asset;
    }

    // 使用者が、そのキャラの実アセットのアビリティを持つ戦闘
    AbilityUseTestFixture CreateBattle(string character)
    {
        var battle = new AbilityUseTestFixture();
        _battles.Add(battle);
        battle.User.Abilities = LoadPlayer(character).Abilities.ToList();
        return battle;
    }

    // 戦闘開始時から1回abilityを使ったときに、そのキャラのEXのチャージが増える量
    static int ChargeGain(string character, AbilityDataAsset ability, ExChargeSettingsDataAsset settings)
    {
        using var manager = new ExChargeManager(settings, new AbilityMotionState());
        var abilities = LoadPlayer(character).Abilities;
        var ex = abilities.Single(a => a.ChargeRequired > 0);
        var user = new CharacterStatus(character, character, null, CharacterTeam.Player, 10f, 100f, 0f, 100)
        {
            Abilities = abilities.ToList()
        };
        var before = manager.GetCharge(user.Id, ex).Value;
        Assert.LessOrEqual(before + settings.ActionCharge, ex.ChargeRequired, "上限で切られると増えた量を比べられないため");

        manager.NotifyAbilityUsed(user, ability);

        return manager.GetCharge(user.Id, ex).Value - before;
    }

    // 実行時と同じく、AbilityMotion_ChildViewと同じGameObjectのAnimatorの0番レイヤーからステートを探す
    static AnimatorState ResolveState(string character)
    {
        var prefab = LoadPlayer(character).ModelPrefab;
        Assert.IsNotNull(prefab, $"{character}: ModelPrefabが未設定");
        var motionView = prefab.GetComponentInChildren<AbilityMotion_ChildView>(true);
        Assert.IsNotNull(motionView, $"{character}: ModelPrefab配下にAbilityMotion_ChildViewが無い");
        var animator = motionView.GetComponent<Animator>();
        Assert.IsNotNull(animator, $"{character}: AbilityMotion_ChildViewと同じGameObjectにAnimatorが無い");
        var controller = animator.runtimeAnimatorController as AnimatorController;
        Assert.IsNotNull(controller, $"{character}: AnimatorControllerが設定されていない");
        var state = FindState(controller.layers[0].stateMachine);
        Assert.IsNotNull(state, $"{controller.name}の0番レイヤーにステート「{MotionStateName}」が無い");
        return state;
    }

    static AnimatorState FindState(AnimatorStateMachine stateMachine)
    {
        foreach (var child in stateMachine.states)
        {
            if (child.state.name == MotionStateName) return child.state;
        }
        foreach (var child in stateMachine.stateMachines)
        {
            var found = FindState(child.stateMachine);
            if (found != null) return found;
        }
        return null;
    }

    static AnimationClip ResolveClip(string character)
    {
        var clip = ResolveState(character).motion as AnimationClip;
        Assert.IsNotNull(clip, $"{character}: ステート「{MotionStateName}」のモーションがアニメーションクリップではない");
        return clip;
    }

    static int CountEvents(string character, string functionName) =>
        AnimationUtility.GetAnimationEvents(ResolveClip(character)).Count(e => e.functionName == functionName);
}
