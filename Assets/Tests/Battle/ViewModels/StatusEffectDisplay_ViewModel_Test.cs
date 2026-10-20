using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// StatusEffectDisplay_ViewModelは、StatusEffectManager.EffectsChangedをキャラIDで絞り込み、
// 通知のたびにGetActiveEffectsをAppliedOrder順(付与順、右端が最新)に並べ直して
// 表示用の読み取り専用構造体StatusEffectIconDataの一覧へ写して流す。購読時には現在の一覧を1回流す。
// Viewが可変なActiveStatusEffectを握らないよう、値を写した一覧を通知のたびに作り直す(設計判断D-132)。
public class StatusEffectDisplay_ViewModel_Test
{
    List<Object> _created;
    StatusEffectManager _manager;
    TurnManager _turnManager;
    CharacterStatus _player;
    CharacterStatus _enemy;
    StatusEffectDisplay_ViewModel _viewModel;
    List<System.IDisposable> _subscriptions;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _subscriptions = new List<System.IDisposable>();
        (_manager, _turnManager, _player, _enemy) = CreateManagerWithCharacters(_created);
        _viewModel = new StatusEffectDisplay_ViewModel(_manager);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
        _subscriptions.Clear();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // 効果が何も付いていないキャラを購読すると、購読直後に空の一覧が1回だけ流れる
    [Test]
    public void ObserveEffects_購読直後に現在の一覧として空の一覧が1回流れる()
    {
        var received = Observe(_player.Id);

        Assert.AreEqual(1, received.Count);
        CollectionAssert.IsEmpty(received[0]);
    }

    // 購読前に付いていた効果は、購読直後に流れる一覧へ含まれる
    [Test]
    public void ObserveEffects_購読前に付いていた効果が購読直後の一覧に含まれる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 5, EffectFrame.None));

        var received = Observe(_player.Id);

        Assert.AreEqual(1, received.Count);
        Assert.AreEqual(2, received[0].Count);
    }

    // 購読中のキャラに効果が付くと、付与後の一覧が流れる
    [Test]
    public void ObserveEffects_効果が付くと付与後の一覧が流れる()
    {
        var received = Observe(_player.Id);

        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        Assert.Greater(received.Count, 1);
        Assert.AreEqual(1, received.Last().Count);
    }

    // 別キャラの効果一覧が変わっても、購読中のキャラの一覧は流れない(キャラIDでの絞り込み)
    [Test]
    public void ObserveEffects_別キャラの効果が変わっても流れない()
    {
        var received = Observe(_player.Id);

        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        Assert.AreEqual(1, received.Count, "購読直後の1回以外は流れないはず");
    }

    // アイコンは付与された順に左から並ぶ(先頭が最も古く、末尾が最も新しい)
    [Test]
    public void ObserveEffects_付与された順に並ぶ()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateBuff("気合", 5, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateBuff("守り", 7, EffectFrame.Silver));

        var latest = Observe(_player.Id).Last();

        CollectionAssert.AreEqual(new[] { 3, 5, 7 }, latest.Select(d => d.RemainingTurns));
    }

    // 同名効果で上書きされた効果は、新たに付与されたものとして末尾(最も新しい位置)へ回る
    [Test]
    public void ObserveEffects_上書きされた効果は末尾へ回る()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateBuff("気合", 5, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateBuff("守り", 7, EffectFrame.Silver));
        var received = Observe(_player.Id);

        _manager.TryApply(_player.Id, CreateBuff("加速", 9, EffectFrame.Silver));

        CollectionAssert.AreEqual(new[] { 5, 7, 9 }, received.Last().Select(d => d.RemainingTurns));
    }

    // バフとデバフはグループ分けされず、混在したまま付与順に並ぶ
    [Test]
    public void ObserveEffects_バフとデバフを分けずに付与順に並ぶ()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));
        _manager.TryApply(_player.Id, CreateBuff("気合", 3, EffectFrame.Silver));

        var latest = Observe(_player.Id).Last();

        CollectionAssert.AreEqual(new[] { true, false, true }, latest.Select(d => d.IsBuff));
    }

    // バフの効果はIsBuffがtrueになる
    [Test]
    public void ObserveEffects_バフはIsBuffがtrueになる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        var latest = Observe(_player.Id).Last();

        Assert.IsTrue(latest[0].IsBuff);
    }

    // デバフの効果はIsBuffがfalseになる
    [Test]
    public void ObserveEffects_デバフはIsBuffがfalseになる()
    {
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));

        var latest = Observe(_player.Id).Last();

        Assert.IsFalse(latest[0].IsBuff);
    }

    // 効果の格(無・銀・金)がそのまま表示用の値へ写される
    [TestCase(EffectFrame.None)]
    [TestCase(EffectFrame.Silver)]
    [TestCase(EffectFrame.Gold)]
    public void ObserveEffects_格がそのまま写される(EffectFrame frame)
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, frame));

        var latest = Observe(_player.Id).Last();

        Assert.AreEqual(frame, latest[0].Frame);
    }

    // 付与直後の残りターンは効果の持続ターンと同じ値になる
    [Test]
    public void ObserveEffects_付与直後の残りターンは持続ターンと同じ()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 4, EffectFrame.Silver));

        var latest = Observe(_player.Id).Last();

        Assert.AreEqual(4, latest[0].RemainingTurns);
    }

    // アイコン画像が設定されている効果は、その画像がそのまま表示用の値へ写される
    [Test]
    public void ObserveEffects_アイコン画像が設定されていればその画像が写される()
    {
        var sprite = CreateSprite();
        var buff = CreateBuff("加速", 3, EffectFrame.Silver);
        buff.Icon = sprite;
        _manager.TryApply(_player.Id, buff);

        var latest = Observe(_player.Id).Last();

        Assert.AreSame(sprite, latest[0].Icon);
    }

    // アイコン画像が未設定の効果は、表示用の値の画像もnull(未設定)になる
    [Test]
    public void ObserveEffects_アイコン画像が未設定なら画像はnullになる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        var latest = Observe(_player.Id).Last();

        Assert.IsTrue(latest[0].Icon == null);
    }

    // アイコン画像が未設定の効果は、仮表示の文字として効果名の1文字目を持つ
    [Test]
    public void ObserveEffects_アイコン画像が未設定なら仮表示の文字は効果名の1文字目になる()
    {
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));

        var latest = Observe(_player.Id).Last();

        Assert.AreEqual("攻", latest[0].PlaceholderLetter);
    }

    // 効果名が空文字の効果は、仮表示の文字が空文字になる
    [Test]
    public void ObserveEffects_効果名が空なら仮表示の文字は空文字になる()
    {
        _manager.TryApply(_player.Id, CreateBuff("", 3, EffectFrame.Silver));

        var latest = Observe(_player.Id).Last();

        Assert.AreEqual(string.Empty, latest[0].PlaceholderLetter);
    }

    // アイコン画像が設定されている効果でも、仮表示の文字(効果名の1文字目)は値として持つ(出し分けはViewが行う)
    [Test]
    public void ObserveEffects_アイコン画像があっても仮表示の文字は効果名の1文字目を持つ()
    {
        var buff = CreateBuff("加速", 3, EffectFrame.Silver);
        buff.Icon = CreateSprite();
        _manager.TryApply(_player.Id, buff);

        var latest = Observe(_player.Id).Last();

        Assert.AreEqual("加", latest[0].PlaceholderLetter);
    }

    // 対象キャラの手番終了で残りターンが減ると、減った後の残りターンを持つ一覧が流れる
    [Test]
    public void ObserveEffects_手番終了で残りターンが減った一覧が流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var received = Observe(_player.Id);

        _turnManager.EndTurn(_player);

        Assert.Greater(received.Count, 1);
        Assert.AreEqual(2, received.Last()[0].RemainingTurns);
    }

    // 他キャラの手番終了では、購読中のキャラの残りターンは変わらず一覧も流れない
    [Test]
    public void ObserveEffects_他キャラの手番終了では流れない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var received = Observe(_player.Id);

        _turnManager.EndTurn(_enemy);

        Assert.AreEqual(1, received.Count, "購読直後の1回以外は流れないはず");
    }

    // 期限切れで最後の効果が消えると、空の一覧が流れる
    [Test]
    public void ObserveEffects_期限切れで最後の効果が消えると空の一覧が流れる()
    {
        _manager.TryApply(_player.Id, CreateBuff("気合", 1, EffectFrame.Silver));
        var received = Observe(_player.Id);

        _turnManager.EndTurn(_player);

        CollectionAssert.IsEmpty(received.Last());
    }

    // バフを奪われたキャラの購読には、奪われた後の一覧が流れる
    [Test]
    public void ObserveEffects_奪われたキャラには奪われた後の一覧が流れる()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var received = Observe(_enemy.Id);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        CollectionAssert.IsEmpty(received.Last());
    }

    // バフを奪ったキャラの購読には、奪ったバフを含む一覧が流れる
    [Test]
    public void ObserveEffects_奪ったキャラには奪ったバフを含む一覧が流れる()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var received = Observe(_player.Id);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.AreEqual(1, received.Last().Count);
        Assert.IsTrue(received.Last()[0].IsBuff);
    }

    // 一度受け取った一覧の値は、その後Model側で残りターンが減っても書き換わらない(値を写した一覧であること)
    [Test]
    public void ObserveEffects_受け取った一覧の値はその後のModel側の変化で書き換わらない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        IReadOnlyList<StatusEffectIconData> firstReceived = null;
        _subscriptions.Add(_viewModel.ObserveEffects(_player.Id).Take(1).Subscribe(list => firstReceived = list));

        _turnManager.EndTurn(_player);

        Assert.IsNotNull(firstReceived);
        Assert.AreEqual(3, firstReceived[0].RemainingTurns);
    }

    // 一度受け取った一覧は、その後Model側で効果が増えても件数が変わらない(生きたリストを渡していないこと)
    [Test]
    public void ObserveEffects_受け取った一覧の件数はその後の付与で変わらない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        IReadOnlyList<StatusEffectIconData> firstReceived = null;
        _subscriptions.Add(_viewModel.ObserveEffects(_player.Id).Take(1).Subscribe(list => firstReceived = list));

        _manager.TryApply(_player.Id, CreateBuff("気合", 3, EffectFrame.Silver));

        Assert.IsNotNull(firstReceived);
        Assert.AreEqual(1, firstReceived.Count);
    }

    // 枠の上限(10件)まで効果が付いているとき、10件すべてが一覧に含まれる
    [Test]
    public void ObserveEffects_上限の10件がすべて一覧に含まれる()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount; i++)
        {
            _manager.TryApply(_player.Id, CreateBuff($"バフ{i}", 3, EffectFrame.Silver));
        }

        var latest = Observe(_player.Id).Last();

        Assert.AreEqual(10, latest.Count);
    }

    // 購読を解除した後は、効果が変わっても一覧は流れない
    [Test]
    public void ObserveEffects_購読解除後は流れない()
    {
        var received = new List<List<StatusEffectIconData>>();
        var subscription = _viewModel.ObserveEffects(_player.Id).Subscribe(list => received.Add(list.ToList()));
        subscription.Dispose();

        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        Assert.AreEqual(1, received.Count, "購読直後の1回以外は流れないはず");
    }

    // Keyは、Model側の付与順の通し番号(ActiveStatusEffect.AppliedOrder)と同じ値になる
    [Test]
    public void ObserveEffects_KeyはAppliedOrderと同じ値になる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));
        var expected = _manager.GetActiveEffects(_player.Id).OrderBy(e => e.AppliedOrder).Select(e => e.AppliedOrder).ToList();

        var latest = Observe(_player.Id).Last();

        CollectionAssert.AreEqual(expected, latest.Select(d => d.Key));
    }

    // 別々に付与された効果は、それぞれ異なるKeyを持つ(付与1回ごとに一意)
    [Test]
    public void ObserveEffects_別々に付与された効果はKeyが重複しない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateBuff("気合", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));

        var latest = Observe(_player.Id).Last();

        Assert.AreEqual(3, latest.Select(d => d.Key).Distinct().Count());
    }

    // 別キャラに付与された効果とも、Keyは重複しない(付与1回ごとに一意)
    [Test]
    public void ObserveEffects_別キャラに付与された効果ともKeyが重複しない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.Silver));

        var playerKey = Observe(_player.Id).Last()[0].Key;
        var enemyKey = Observe(_enemy.Id).Last()[0].Key;

        Assert.AreNotEqual(playerKey, enemyKey);
    }

    // 同名の効果を付け直すと、付け直した効果は新しいKeyになる
    [Test]
    public void ObserveEffects_同名の効果を付け直すと新しいKeyになる()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var received = Observe(_player.Id);
        var keyBefore = received.Last()[0].Key;

        _manager.TryApply(_player.Id, CreateBuff("加速", 5, EffectFrame.Silver));

        Assert.AreNotEqual(keyBefore, received.Last()[0].Key);
    }

    // 奪取で移ったバフは、奪った側では奪われる前と異なる新しいKeyになる
    [Test]
    public void ObserveEffects_奪取で移ったバフは新しいKeyになる()
    {
        _manager.TryApply(_enemy.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var keyBefore = Observe(_enemy.Id).Last()[0].Key;
        var received = Observe(_player.Id);

        _manager.TryTransferOneBuff(_enemy.Id, _player.Id);

        Assert.AreEqual(1, received.Last().Count, "前提: 奪ったバフが付いているはず");
        Assert.AreNotEqual(keyBefore, received.Last()[0].Key);
    }

    // 手番終了で残りターンが減っただけでは、Keyは変わらない
    [Test]
    public void ObserveEffects_残りターンが減っただけではKeyは変わらない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        var received = Observe(_player.Id);
        var keyBefore = received.Last()[0].Key;

        _turnManager.EndTurn(_player);

        Assert.AreEqual(2, received.Last()[0].RemainingTurns, "前提: 残りターンが減っているはず");
        Assert.AreEqual(keyBefore, received.Last()[0].Key);
    }

    // 他の効果が解除されても、残った効果のKeyは変わらない
    [Test]
    public void ObserveEffects_他の効果が解除されても残った効果のKeyは変わらない()
    {
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver));
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None));
        var received = Observe(_player.Id);
        var debuffKeyBefore = received.Last()[1].Key;

        _manager.TryRemoveOneBuff(_player.Id);

        Assert.AreEqual(1, received.Last().Count, "前提: バフだけが解除されているはず");
        Assert.AreEqual(debuffKeyBefore, received.Last()[0].Key);
    }

    // ---- 分類→画像の対応表(StatusEffectIconTableDataAsset)による画像の決め方 ----

    // 対応表があっても、効果アセットのIconが設定されていればそれが優先される(個別の上書き)
    [Test]
    public void ObserveEffects_対応表があっても効果アセットのIconが優先される()
    {
        var table = CreateIconTable();
        var ownIcon = CreateSprite();
        var buff = CreateBuff("かばう", 3, EffectFrame.Silver, BuffCategory.Cover);
        buff.Icon = ownIcon;
        _manager.TryApply(_player.Id, buff);

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.AreSame(ownIcon, latest[0].Icon);
    }

    // Icon未設定でCategory=Coverのバフは、対応表のCoverBuffIconになる
    [Test]
    public void ObserveEffects_Icon未設定のCoverバフは対応表のCoverBuffIconになる()
    {
        var table = CreateIconTable();
        _manager.TryApply(_player.Id, CreateBuff("かばう", 3, EffectFrame.Silver, BuffCategory.Cover));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.AreSame(table.CoverBuffIcon, latest[0].Icon);
    }

    // Icon未設定でCover以外のバフは、対応表のOtherBuffIconになる
    [Test]
    public void ObserveEffects_Icon未設定のCover以外のバフは対応表のOtherBuffIconになる()
    {
        var table = CreateIconTable();
        _manager.TryApply(_player.Id, CreateBuff("加速", 3, EffectFrame.Silver, BuffCategory.Other));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.AreSame(table.OtherBuffIcon, latest[0].Icon);
    }

    // Icon未設定でCategory=AttackDownのデバフは、対応表のAttackDownIconになる
    [Test]
    public void ObserveEffects_Icon未設定のAttackDownデバフは対応表のAttackDownIconになる()
    {
        var table = CreateIconTable();
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None, DebuffCategory.AttackDown));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.AreSame(table.AttackDownIcon, latest[0].Icon);
    }

    // Icon未設定でCategory=DefenseDownのデバフは、対応表のDefenseDownIconになる
    [Test]
    public void ObserveEffects_Icon未設定のDefenseDownデバフは対応表のDefenseDownIconになる()
    {
        var table = CreateIconTable();
        _manager.TryApply(_player.Id, CreateDebuff("守備力ダウン", 3, EffectFrame.None, DebuffCategory.DefenseDown));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.AreSame(table.DefenseDownIcon, latest[0].Icon);
    }

    // Icon未設定でCategory=SpeedDownのデバフは、対応表のSpeedDownIconになる
    [Test]
    public void ObserveEffects_Icon未設定のSpeedDownデバフは対応表のSpeedDownIconになる()
    {
        var table = CreateIconTable();
        _manager.TryApply(_player.Id, CreateDebuff("素早さダウン", 3, EffectFrame.None, DebuffCategory.SpeedDown));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.AreSame(table.SpeedDownIcon, latest[0].Icon);
    }

    // Icon未設定でCategory=Trapのデバフは、対応表のTrapIconになる
    [Test]
    public void ObserveEffects_Icon未設定のTrapデバフは対応表のTrapIconになる()
    {
        var table = CreateIconTable();
        _manager.TryApply(_player.Id, CreateDebuff("トラップ", 3, EffectFrame.None, DebuffCategory.Trap));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.AreSame(table.TrapIcon, latest[0].Icon);
    }

    // Icon未設定でCategory=Otherのデバフは、対応表のOtherDebuffIconになる
    [Test]
    public void ObserveEffects_Icon未設定のOtherデバフは対応表のOtherDebuffIconになる()
    {
        var table = CreateIconTable();
        _manager.TryApply(_player.Id, CreateDebuff("毒", 3, EffectFrame.None, DebuffCategory.Other));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.AreSame(table.OtherDebuffIcon, latest[0].Icon);
    }

    // 対応表の該当欄(バフ)が未設定なら、他の欄へ流用せず画像はnullになる
    [Test]
    public void ObserveEffects_対応表のバフの該当欄が未設定なら画像はnullになる()
    {
        var table = CreateIconTable();
        table.CoverBuffIcon = null;
        _manager.TryApply(_player.Id, CreateBuff("かばう", 3, EffectFrame.Silver, BuffCategory.Cover));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.IsTrue(latest[0].Icon == null);
    }

    // 対応表の該当欄(デバフ)が未設定なら、他の欄へ流用せず画像はnullになる
    [Test]
    public void ObserveEffects_対応表のデバフの該当欄が未設定なら画像はnullになる()
    {
        var table = CreateIconTable();
        table.TrapIcon = null;
        _manager.TryApply(_player.Id, CreateDebuff("トラップ", 3, EffectFrame.None, DebuffCategory.Trap));

        var latest = ObserveWithTable(table, _player.Id).Last();

        Assert.IsTrue(latest[0].Icon == null);
    }

    // 対応表にnullを渡した場合は対応表なしと同じで、Icon未設定なら画像はnullになる
    [Test]
    public void ObserveEffects_対応表がnullならIcon未設定の画像はnullになる()
    {
        _manager.TryApply(_player.Id, CreateBuff("かばう", 3, EffectFrame.Silver, BuffCategory.Cover));

        var latest = ObserveWithTable(null, _player.Id).Last();

        Assert.IsTrue(latest[0].Icon == null);
    }

    // 1引数のコンストラクタ(対応表なし)では、分類に関係なくIcon未設定なら画像はnullになる
    [Test]
    public void ObserveEffects_対応表なしのコンストラクタではIcon未設定のデバフの画像はnullになる()
    {
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 3, EffectFrame.None, DebuffCategory.AttackDown));

        var latest = Observe(_player.Id).Last();

        Assert.IsTrue(latest[0].Icon == null);
    }

    // 表示用の値StatusEffectIconDataは構造体(値型)である
    [Test]
    public void StatusEffectIconData_値型である()
    {
        Assert.IsTrue(typeof(StatusEffectIconData).IsValueType);
    }

    // ---- 効果1件をアイコン表示値へ写す公開メソッド(ToIconData。ticket-274でバフ・デバフ確認画面と共用するため公開) ----

    // ToIconDataで写した値は、頭上の列(ObserveEffects)に流れる同じ効果の値と一致する(同じ見た目になる)
    [Test]
    public void ToIconData_ObserveEffectsに流れる値と一致する()
    {
        _manager.TryApply(_player.Id, CreateDebuff("攻撃力ダウン", 4, EffectFrame.Gold));
        var expected = Observe(_player.Id).Last()[0];

        var actual = _viewModel.ToIconData(_manager.GetActiveEffects(_player.Id)[0]);

        Assert.AreEqual(expected, actual);
    }

    // 対応表付きのViewModelでも、ToIconDataで写した画像は頭上の列(ObserveEffects)に流れる画像と一致する
    [Test]
    public void ToIconData_対応表付きでもObserveEffectsと同じ画像になる()
    {
        var table = CreateIconTable();
        var viewModel = new StatusEffectDisplay_ViewModel(_manager, table);
        _manager.TryApply(_player.Id, CreateBuff("かばう", 3, EffectFrame.Silver, BuffCategory.Cover));
        var expected = ObserveWithTable(table, _player.Id).Last()[0];

        var actual = viewModel.ToIconData(_manager.GetActiveEffects(_player.Id)[0]);

        Assert.AreSame(expected.Icon, actual.Icon);
    }

    // 購読し、流れてきた一覧をその時点の複製として記録する
    List<List<StatusEffectIconData>> Observe(string characterId)
    {
        var received = new List<List<StatusEffectIconData>>();
        _subscriptions.Add(_viewModel.ObserveEffects(characterId).Subscribe(list => received.Add(list.ToList())));
        return received;
    }

    BuffDataAsset CreateBuff(string name, int duration, EffectFrame frame)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name, int duration, EffectFrame frame)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    // 対応表付きのViewModelで購読し、流れてきた一覧をその時点の複製として記録する
    List<List<StatusEffectIconData>> ObserveWithTable(StatusEffectIconTableDataAsset table, string characterId)
    {
        var viewModel = new StatusEffectDisplay_ViewModel(_manager, table);
        var received = new List<List<StatusEffectIconData>>();
        _subscriptions.Add(viewModel.ObserveEffects(characterId).Subscribe(list => received.Add(list.ToList())));
        return received;
    }

    // 全欄にそれぞれ別のSpriteを入れた対応表を作る(どの欄から引かれたかをAssert.AreSameで区別できるようにする)
    StatusEffectIconTableDataAsset CreateIconTable()
    {
        var table = ScriptableObject.CreateInstance<StatusEffectIconTableDataAsset>();
        _created.Add(table);
        table.CoverBuffIcon = CreateSprite();
        table.OtherBuffIcon = CreateSprite();
        table.AttackDownIcon = CreateSprite();
        table.DefenseDownIcon = CreateSprite();
        table.SpeedDownIcon = CreateSprite();
        table.TrapIcon = CreateSprite();
        table.OtherDebuffIcon = CreateSprite();
        return table;
    }

    BuffDataAsset CreateBuff(string name, int duration, EffectFrame frame, BuffCategory category)
    {
        var asset = CreateBuff(name, duration, frame);
        asset.Category = category;
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name, int duration, EffectFrame frame, DebuffCategory category)
    {
        var asset = CreateDebuff(name, duration, frame);
        asset.Category = category;
        return asset;
    }

    Sprite CreateSprite()
    {
        var texture = new Texture2D(1, 1);
        _created.Add(texture);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.zero);
        _created.Add(sprite);
        return sprite;
    }

    static (StatusEffectManager manager, TurnManager turnManager, CharacterStatus player, CharacterStatus enemy) CreateManagerWithCharacters(List<Object> created)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 10f;
        player.HP = 100;
        EnsureId(player);
        created.Add(player);

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;
        enemy.HP = 100;
        EnsureId(enemy);
        created.Add(enemy);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new StatusEffectManager(turnManager, battleMemberManager);

        var playerStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemyStatus = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        return (manager, turnManager, playerStatus, enemyStatus);
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
