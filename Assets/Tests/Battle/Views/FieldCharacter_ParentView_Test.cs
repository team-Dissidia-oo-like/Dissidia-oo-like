using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DG.Tweening;
using NUnit.Framework;
using TMPro;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;
using R3;

// FieldCharacter_ParentViewは、戦闘開始演出のうちコード側でしかできない処理(味方/敵のInstantiate・
// 入場移動・モーション再生・戦闘開始通知)だけを担当し、進行そのものはTimeline上のSignal Emitterが駆動する。
// テストではTimelineを再生せず、シグナルの受け口(OnAllyEntrySignal等)を直接呼んで検証する。
//
// [Inject]が付くConstructは通常のpublicメソッドのため、VContainerを経由せず直接呼び出し、
// [SerializeField]のInspector相当の値はリフレクションで注入する。
// 入場移動のDOTweenはEditModeでは時間が進まないため、DOTween.Complete()で明示的に完了させて最終座標を検証する。
// 通知の表示時間待ち(UniTask.Delay)はEditModeでは進まないため、Subscribeのコールバック内の
// 最初のawaitより前(同期的に確定する範囲)だけを検証対象とする。
public class FieldCharacter_ParentView_Test
{
    const string IdleStateName = "Idle"; // 既定ステート。JumpIn/Roarへ遷移していないことの確認に使う
    const string JumpInStateName = "JumpIn";
    const string RoarStateName = "Roar";

    static readonly Vector3 ModelLocalPosition = new(0, 1, 0); // プレハブ内のModel子オブジェクトのローカル座標(入場移動で動かされないことの確認に使う)

    List<Object> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
    }

    [TearDown]
    public void TearDown()
    {
        DOTween.KillAll(); // 破棄済みTransformを参照するTweenが次のテストへ持ち越されないようにする

        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // ---------------- Construct(味方の初期配置) ----------------

    // 味方は入場開始位置(スロット位置から_allyEntryOffsetぶん戻した座標)に、_nodeRoot配下として生成される
    [Test]
    public void Construct_味方は入場開始位置に_nodeRoot配下として生成される()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);

        var ally = GetAllyTransforms(fixture.View).Single();
        Assert.AreSame(fixture.NodeRoot, ally.parent);
        Assert.That(ally.localPosition, Is.EqualTo(fixture.AllySlotPositions[0] - fixture.AllyEntryOffset).Using(Vector3EqualityComparer.Instance));
    }

    // 味方が複数いる場合、PartyIndexの順に各スロットへ対応した入場開始位置へ生成される
    [Test]
    public void Construct_味方が複数のときはスロット順に対応した位置へ生成される()
    {
        var fixture = CreateFixture(allyCount: 3, enemyCount: 1);

        var allies = GetAllyTransforms(fixture.View);
        Assert.AreEqual(3, allies.Count);
        for (var i = 0; i < allies.Count; i++)
        {
            Assert.That(allies[i].localPosition, Is.EqualTo(fixture.AllySlotPositions[i] - fixture.AllyEntryOffset).Using(Vector3EqualityComparer.Instance),
                $"{i}体目は{i}番目のスロットに対応した入場開始位置にいるはず");
        }
    }

    // 敵はConstructの時点では生成されず(Timeline上のEnemySpawnシグナルまで待つ)、EnemyTransformsは空のまま
    [Test]
    public void Construct_敵はまだ生成されない()
    {
        var fixture = CreateFixture(allyCount: 2, enemyCount: 2);

        Assert.AreEqual(0, fixture.View.EnemyTransforms.Count);
    }

    // 味方0人(境界値)でも例外を投げず、何も生成しない
    [Test]
    public void Construct_味方0人でも例外を投げず何も生成しない()
    {
        Assert.DoesNotThrow(() => CreateFixture(allyCount: 0, enemyCount: 1));
    }

    // スロット数が人数とちょうど同じ(境界値)場合はエラーにならず、全員ぶん生成される
    [Test]
    public void Construct_スロット数が人数とちょうど同じなら全員生成される()
    {
        var fixture = CreateFixture(allyCount: 2, enemyCount: 2, allySlotCount: 2, enemySlotCount: 2);

        Assert.AreEqual(2, GetAllyTransforms(fixture.View).Count);
    }

    // 味方スロットが1件足りない(境界値)場合、エラーログを出して早期returnし、味方を1体も生成しない
    [Test]
    public void Construct_味方スロットが不足しているとエラーログを出して何も生成しない()
    {
        LogAssert.Expect(LogType.Error, new Regex("_allySlotPositions"));

        var fixture = CreateFixture(allyCount: 2, enemyCount: 1, allySlotCount: 1);

        Assert.AreEqual(0, GetAllyTransforms(fixture.View).Count);
    }

    // 敵スロットが不足している場合も早期returnするため、検証より後ろにある味方の生成自体が行われない
    [Test]
    public void Construct_敵スロットが不足しているとエラーログを出し味方も生成しない()
    {
        LogAssert.Expect(LogType.Error, new Regex("_enemySlotPositions"));

        var fixture = CreateFixture(allyCount: 1, enemyCount: 2, enemySlotCount: 1);

        Assert.AreEqual(0, GetAllyTransforms(fixture.View).Count);
    }

    // 演出を駆動するPlayableDirector(_introDirector)がInspectorで未設定の場合、エラーログを出して早期returnする
    [Test]
    public void Construct_introDirectorが未設定ならエラーログを出し味方を生成しない()
    {
        LogAssert.Expect(LogType.Error, new Regex("_introDirector"));

        var fixture = CreateFixture(allyCount: 1, enemyCount: 1, withIntroDirector: false);

        Assert.AreEqual(0, GetAllyTransforms(fixture.View).Count);
    }

    // ---------------- OnAllyEntrySignal(味方の入場) ----------------

    // 入場移動はキャラクターのルートTransformに対して行われ、完了するとスロット位置へ着く
    [Test]
    public void OnAllyEntrySignal_入場移動が完了するとスロット位置へ着く()
    {
        var fixture = CreateFixture(allyCount: 2, enemyCount: 1);

        fixture.View.OnAllyEntrySignal();
        CompleteEntryTweens(fixture); // EditModeでは時間が進まないため、Tweenを明示的に完了させる

        var allies = GetAllyTransforms(fixture.View);
        for (var i = 0; i < allies.Count; i++)
        {
            Assert.That(allies[i].localPosition, Is.EqualTo(fixture.AllySlotPositions[i]).Using(Vector3EqualityComparer.Instance));
        }
    }

    // 入場移動の対象はルートTransformであり、EntryMotion_ChildViewが乗っている子のModelオブジェクトは動かさない
    // (子を動かすとルートとの座標がずれ、TryGetTransformを使う頭上UI・ダメージポップアップの位置が狂うため)
    [Test]
    public void OnAllyEntrySignal_子のModelオブジェクトは移動させない()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);
        var model = GetAllyTransforms(fixture.View).Single().GetComponentInChildren<EntryMotion_ChildView>().transform;

        fixture.View.OnAllyEntrySignal();
        CompleteEntryTweens(fixture);

        Assert.That(model.localPosition, Is.EqualTo(ModelLocalPosition).Using(Vector3EqualityComparer.Instance),
            "移動対象はルートTransformのみで、子のModelのローカル座標は変わらないはず");
    }

    // 入場移動にかける秒数としてInspectorの_allyEntryDurationが使われる
    [Test]
    public void OnAllyEntrySignal_移動の所要時間に_allyEntryDurationが使われる()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);
        var ally = GetAllyTransforms(fixture.View).Single();

        fixture.View.OnAllyEntrySignal();

        var tweens = DOTween.TweensByTarget(ally);
        Assert.IsNotNull(tweens, "ルートTransformを対象としたTweenが生成されているはず");
        Assert.AreEqual(1, tweens.Count);
        Assert.AreEqual(fixture.AllyEntryDuration, tweens[0].Duration(), 1e-4f);
    }

    // 入場と同時に、各味方の子にあるEntryMotion_ChildViewへジャンプ入場モーションの再生が委譲される
    [Test]
    public void OnAllyEntrySignal_味方のEntryMotionにJumpInが再生される()
    {
        var fixture = CreateFixture(allyCount: 2, enemyCount: 1);
        var animators = GetEntryMotionAnimators(GetAllyTransforms(fixture.View));

        fixture.View.OnAllyEntrySignal();

        foreach (var animator in animators)
        {
            AssertCurrentState(animator, JumpInStateName);
        }
    }

    // EntryMotion_ChildViewを持たないキャラクタープレハブ(モーション未設定)でも例外を投げず、入場移動だけは行われる
    [Test]
    public void OnAllyEntrySignal_EntryMotionを持たない味方でも例外を投げず移動する()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1, withEntryMotion: false);

        Assert.DoesNotThrow(() => fixture.View.OnAllyEntrySignal());
        CompleteEntryTweens(fixture);

        Assert.That(GetAllyTransforms(fixture.View).Single().localPosition,
            Is.EqualTo(fixture.AllySlotPositions[0]).Using(Vector3EqualityComparer.Instance));
    }

    // 味方が1人もいない状態でシグナルを受けても例外を投げない(0件ループ)
    [Test]
    public void OnAllyEntrySignal_味方が0人でも例外を投げない()
    {
        var fixture = CreateFixture(allyCount: 0, enemyCount: 1);

        Assert.DoesNotThrow(() => fixture.View.OnAllyEntrySignal());
    }

    // Timelineのループ・再再生でシグナルが二重発火しても、最終的な到達位置はスロット位置のままになる
    [Test]
    public void OnAllyEntrySignal_二重発火しても最終的にスロット位置へ着く()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);

        fixture.View.OnAllyEntrySignal();
        fixture.View.OnAllyEntrySignal();
        CompleteEntryTweens(fixture);

        Assert.That(GetAllyTransforms(fixture.View).Single().localPosition,
            Is.EqualTo(fixture.AllySlotPositions[0]).Using(Vector3EqualityComparer.Instance));
    }

    // ---------------- OnEnemySpawnSignal(敵の出現) ----------------

    // 敵は入場オフセットを持たず、スロット位置そのものに_nodeRoot配下として生成される
    [Test]
    public void OnEnemySpawnSignal_敵はスロット位置に_nodeRoot配下として生成される()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 2);

        fixture.View.OnEnemySpawnSignal();

        Assert.AreEqual(2, fixture.View.EnemyTransforms.Count);
        for (var i = 0; i < fixture.View.EnemyTransforms.Count; i++)
        {
            Assert.AreSame(fixture.NodeRoot, fixture.View.EnemyTransforms[i].parent);
            Assert.That(fixture.View.EnemyTransforms[i].localPosition, Is.EqualTo(fixture.EnemySlotPositions[i]).Using(Vector3EqualityComparer.Instance));
        }
    }

    // Timelineのループ・再再生でシグナルが二重発火しても、敵が二重に生成されない
    [Test]
    public void OnEnemySpawnSignal_二重発火しても敵は二重生成されない()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 2);

        fixture.View.OnEnemySpawnSignal();
        fixture.View.OnEnemySpawnSignal();

        Assert.AreEqual(2, fixture.View.EnemyTransforms.Count);
    }

    // 敵0体(境界値)の場合は何も生成されず、二重発火しても例外を投げない
    [Test]
    public void OnEnemySpawnSignal_敵0体なら何も生成せず二重発火しても例外を投げない()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 0);

        fixture.View.OnEnemySpawnSignal();
        Assert.DoesNotThrow(() => fixture.View.OnEnemySpawnSignal());

        Assert.AreEqual(0, fixture.View.EnemyTransforms.Count);
    }

    // ---------------- OnEnemyRoarSignal(敵の咆哮) ----------------

    // 生成済みの敵全員のEntryMotion_ChildViewへ咆哮モーションの再生が委譲される
    [Test]
    public void OnEnemyRoarSignal_生成済みの敵全員にRoarが再生される()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 2);
        SpawnEnemies(fixture);
        var animators = GetEntryMotionAnimators(fixture.View.EnemyTransforms);

        fixture.View.OnEnemyRoarSignal();

        foreach (var animator in animators)
        {
            AssertCurrentState(animator, RoarStateName);
        }
    }

    // 敵がまだ生成されていない状態(EnemySpawnシグナルより前)で咆哮シグナルを受けても例外を投げない
    [Test]
    public void OnEnemyRoarSignal_敵が未生成でも例外を投げない()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 2);

        Assert.DoesNotThrow(() => fixture.View.OnEnemyRoarSignal());
    }

    // EntryMotion_ChildViewを持たない敵プレハブでも例外を投げずスキップされる
    [Test]
    public void OnEnemyRoarSignal_EntryMotionを持たない敵でも例外を投げない()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 2, withEntryMotion: false);
        fixture.View.OnEnemySpawnSignal();

        Assert.DoesNotThrow(() => fixture.View.OnEnemyRoarSignal());
    }

    // 咆哮シグナルは味方には影響しない(味方は入場モーションのまま既定ステートから変わらない)
    [Test]
    public void OnEnemyRoarSignal_味方のモーションには影響しない()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);
        SpawnEnemies(fixture);
        var allyAnimator = GetEntryMotionAnimators(GetAllyTransforms(fixture.View)).Single();

        fixture.View.OnEnemyRoarSignal();

        AssertCurrentState(allyAnimator, IdleStateName);
    }

    // ---------------- OnIntroFinishedSignal(戦闘開始通知) ----------------

    // 出現演出の完了通知が来るまで、IsIntroFinishedはfalseのまま
    [Test]
    public void Construct_直後はIsIntroFinishedがfalse()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);

        Assert.IsFalse(fixture.ViewModel.IsIntroFinished.CurrentValue);
    }

    // IntroFinishedシグナルを受けるとViewModel経由でBattleIntroStateへ完了が伝わる
    [Test]
    public void OnIntroFinishedSignal_IsIntroFinishedがtrueになる()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);

        fixture.View.OnIntroFinishedSignal();

        Assert.IsTrue(fixture.ViewModel.IsIntroFinished.CurrentValue);
    }

    // シグナルが二重発火しても完了状態はtrueのままで、購読者への通知も1回だけになる
    [Test]
    public void OnIntroFinishedSignal_二重発火しても通知は1回だけ()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);
        var received = new List<bool>();
        using var subscription = fixture.ViewModel.IsIntroFinished.Subscribe(value => received.Add(value));

        fixture.View.OnIntroFinishedSignal();
        fixture.View.OnIntroFinishedSignal();

        Assert.IsTrue(fixture.ViewModel.IsIntroFinished.CurrentValue);
        CollectionAssert.AreEqual(new[] { false, true }, received); // 購読直後(false) → 完了通知(true)のみ
    }

    // ---------------- TryGetTransform ----------------

    // 味方のPartyIndexに対応する、生成済みのTransformを解決できる
    [Test]
    public void TryGetTransform_味方のPartyIndexに対応するTransformを返す()
    {
        var fixture = CreateFixture(allyCount: 2, enemyCount: 1);
        var character = CreateCharacter(CharacterTeam.Player, partyIndex: 1);

        var result = fixture.View.TryGetTransform(character, out var transform);

        Assert.IsTrue(result);
        Assert.AreSame(GetAllyTransforms(fixture.View)[1], transform);
    }

    // 敵は生成後(EnemySpawnシグナル後)であればPartyIndexから解決できる
    [Test]
    public void TryGetTransform_敵は生成後に解決できる()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 2);
        fixture.View.OnEnemySpawnSignal();
        var character = CreateCharacter(CharacterTeam.Enemy, partyIndex: 1);

        var result = fixture.View.TryGetTransform(character, out var transform);

        Assert.IsTrue(result);
        Assert.AreSame(fixture.View.EnemyTransforms[1], transform);
    }

    // 敵がまだ生成されていない場合はfalseを返し、outにはnullが入る
    [Test]
    public void TryGetTransform_敵が未生成のときはfalseとnullを返す()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 2);
        var character = CreateCharacter(CharacterTeam.Enemy, partyIndex: 0);

        var result = fixture.View.TryGetTransform(character, out var transform);

        Assert.IsFalse(result);
        Assert.IsNull(transform);
    }

    // 生成済みの末尾のインデックス(Count-1、境界値)は解決できる
    [Test]
    public void TryGetTransform_末尾のPartyIndexは解決できる()
    {
        var fixture = CreateFixture(allyCount: 3, enemyCount: 1);
        var character = CreateCharacter(CharacterTeam.Player, partyIndex: 2);

        Assert.IsTrue(fixture.View.TryGetTransform(character, out var transform));
        Assert.AreSame(GetAllyTransforms(fixture.View)[2], transform);
    }

    // 生成数と同じインデックス(Count、境界値のひとつ外側)はfalseを返す
    [Test]
    public void TryGetTransform_生成数と同じPartyIndexはfalseを返す()
    {
        var fixture = CreateFixture(allyCount: 3, enemyCount: 1);
        var character = CreateCharacter(CharacterTeam.Player, partyIndex: 3);

        Assert.IsFalse(fixture.View.TryGetTransform(character, out var transform));
        Assert.IsNull(transform);
    }

    // ---------------- HPストッパー解除通知の購読 ----------------

    // HpStopperReleaseNoticeState.RequestNoticeが要求されると、通知プレハブが生成されメッセージが反映される
    [Test]
    public void Construct_HPストッパー解除通知が要求されるとプレハブが生成されメッセージが反映される()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);

        fixture.NoticeState.RequestNotice("解除された！");

        var noticeViews = fixture.AbilityNameUiRoot.GetComponentsInChildren<HpStopperReleaseNotice_View>();
        Assert.AreEqual(1, noticeViews.Length, "通知プレハブが1件生成されているはず");
        Assert.AreEqual("解除された！", GetPrivateField<TMP_Text>(noticeViews[0], "_messageText").text);
    }

    // 生成された通知は_abilityNameUiRoot配下に、_abilityNameAnchoredPosition(アビリティ名ポップアップと共用)の位置で生成される
    [Test]
    public void Construct_通知は指定位置に_abilityNameUiRoot配下として生成される()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1, anchoredPosition: new Vector2(12, 34));

        fixture.NoticeState.RequestNotice("msg");

        var noticeView = fixture.AbilityNameUiRoot.GetComponentInChildren<HpStopperReleaseNotice_View>();
        Assert.IsNotNull(noticeView);
        Assert.AreSame(fixture.AbilityNameUiRoot, noticeView.transform.parent);
        Assert.AreEqual(new Vector2(12, 34), ((RectTransform)noticeView.transform).anchoredPosition);
    }

    // アビリティ名ポップアップと異なり、次の通知が来ても前回のインスタンスを破棄しない
    // (HpStopperReleaseNoticeState側のキューが1件ずつしか発火させないため、多重表示防止のための即時破棄は不要)
    [Test]
    public void Construct_連続した通知で前回のインスタンスが破棄されず両方残る()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);

        fixture.NoticeState.RequestNotice("1件目");
        fixture.NoticeState.NotifyNoticeFinished(); // 1件目の表示完了(View側からの通知)を模擬する
        fixture.NoticeState.RequestNotice("2件目");

        var noticeViews = fixture.AbilityNameUiRoot.GetComponentsInChildren<HpStopperReleaseNotice_View>();
        Assert.AreEqual(2, noticeViews.Length, "前回のインスタンスは破棄されず残ったまま、2件目が追加生成されるはず");

        var texts = noticeViews.Select(v => GetPrivateField<TMP_Text>(v, "_messageText").text).OrderBy(t => t).ToList();
        CollectionAssert.AreEqual(new[] { "1件目", "2件目" }, texts);
    }

    // 複数体が同時に解除された場合でも、1件目の表示完了通知が返るまで2件目のプレハブは生成されない(キューに積まれたまま)
    [Test]
    public void Construct_表示完了前に複数要求しても同時には1件しか生成されない()
    {
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1);

        fixture.NoticeState.RequestNotice("1件目");
        fixture.NoticeState.RequestNotice("2件目");

        var noticeViews = fixture.AbilityNameUiRoot.GetComponentsInChildren<HpStopperReleaseNotice_View>();
        Assert.AreEqual(1, noticeViews.Length);
        Assert.AreEqual("1件目", GetPrivateField<TMP_Text>(noticeViews[0], "_messageText").text);
    }

    // Constructがスロット数不足で早期returnした場合、OnNoticeRequestedの購読自体が行われないため、
    // その後に通知を要求しても例外は起きずプレハブも生成されない
    [Test]
    public void Construct_スロット不足で早期returnした場合は通知を要求してもプレハブが生成されない()
    {
        LogAssert.Expect(LogType.Error, new Regex("_allySlotPositions"));
        var fixture = CreateFixture(allyCount: 1, enemyCount: 1, allySlotCount: 0);

        Assert.DoesNotThrow(() => fixture.NoticeState.RequestNotice("msg"));

        Assert.AreEqual(0, fixture.AbilityNameUiRoot.GetComponentsInChildren<HpStopperReleaseNotice_View>().Length);
    }

    // ---------------- OnHit(回復ヒットでは被弾モーションを出さない。チケット#317) ----------------
    // 実際のゲームと同じく、使用者(actor)はBattleMemberManager上の味方(PartyIndex=0)で、AbilityMotion_ChildViewを持つ。
    // 対象はPartyIndex=1以降の味方。

    // ダメージヒット(対照): 生きている対象は被弾(Damaged)ステートが再生される
    [Test]
    public void OnHit_ダメージヒットでは被弾モーションが再生される()
    {
        var fixture = CreateFixture(allyCount: 2, enemyCount: 1);
        AttachActorMotion(fixture);
        var animator = AttachHitReaction(GetAllyTransforms(fixture.View)[1]);
        var target = GetAlly(fixture, 1);

        RequestAndNotifyHit(fixture, new AbilityHitTargetDamage(target, 10));

        AssertCurrentState(animator, "Damaged");
    }

    // 回復ヒットでは、生きている対象に被弾(Damaged)ステートが再生されない
    [Test]
    public void OnHit_回復ヒットでは被弾モーションが再生されない()
    {
        var fixture = CreateFixture(allyCount: 2, enemyCount: 1);
        AttachActorMotion(fixture);
        var animator = AttachHitReaction(GetAllyTransforms(fixture.View)[1]);
        var target = GetAlly(fixture, 1);

        RequestAndNotifyHit(fixture, new AbilityHitTargetDamage(target, 60, isHeal: true));

        AssertCurrentState(animator, IdleStateName);
    }

    // 回復ヒットでは、HP0(戦闘不能)の対象にも戦闘不能(Down)ステートが再生されない
    [Test]
    public void OnHit_回復ヒットでは戦闘不能モーションが再生されない()
    {
        var fixture = CreateFixture(allyCount: 2, enemyCount: 1);
        AttachActorMotion(fixture);
        var animator = AttachHitReaction(GetAllyTransforms(fixture.View)[1]);
        var target = GetAlly(fixture, 1);
        target.SetCurrentHp(0);

        RequestAndNotifyHit(fixture, new AbilityHitTargetDamage(target, 60, isHeal: true));

        AssertCurrentState(animator, IdleStateName);
    }

    // 同じ1ヒットに回復とダメージが混在するとき、ダメージの対象にだけ被弾モーションが再生される
    [Test]
    public void OnHit_回復とダメージが混在するときダメージの対象にだけ被弾モーションが再生される()
    {
        var fixture = CreateFixture(allyCount: 3, enemyCount: 1);
        AttachActorMotion(fixture);
        var allies = GetAllyTransforms(fixture.View);
        var healedAnimator = AttachHitReaction(allies[1]);
        var damagedAnimator = AttachHitReaction(allies[2]);
        var healed = GetAlly(fixture, 1);
        var damaged = GetAlly(fixture, 2);

        RequestAndNotifyHit(fixture, new AbilityHitTargetDamage(healed, 60, isHeal: true), new AbilityHitTargetDamage(damaged, 10));

        AssertCurrentState(healedAnimator, IdleStateName);
        AssertCurrentState(damagedAnimator, "Damaged");
    }

    // ---------------- ヘルパー ----------------

    // (ここから #317 の回復ヒット用ヘルパー)
    // 対象のルート配下のModel(Animator付き)に、Idle/Damaged/Downを持つControllerとHitReaction_ChildViewを付ける
    Animator AttachHitReaction(Transform characterRoot)
    {
        var animator = characterRoot.GetComponentInChildren<Animator>();
        var controller = Spawn(new AnimatorController());
        controller.AddLayer("Base Layer");
        var stateMachine = controller.layers[0].stateMachine;
        stateMachine.AddState(IdleStateName); // 最初に追加したステートが既定ステートになる
        stateMachine.AddState("Damaged");
        stateMachine.AddState("Down");
        animator.runtimeAnimatorController = controller;
        animator.Rebind(); // 後から差し替えたControllerのステートをHasStateで見つけられるようにする

        var hitReaction = animator.gameObject.AddComponent<HitReaction_ChildView>();
        SetPrivateField(hitReaction, "_animator", animator); // クローン側のAwakeはEditModeで呼ばれないことがあるため注入する
        return animator;
    }

    // PlayerDataAsset.HPの既定は0で戦闘不能扱いになるため、生きている状態(HP満タン)で取り出す
    static CharacterStatus GetAlly(Fixture fixture, int partyIndex)
    {
        var ally = fixture.BattleMemberManager.Characters.Single(c => c.Team == CharacterTeam.Player && c.PartyIndex == partyIndex);
        ally.SetCurrentHp(ally.MaxHp);
        return ally;
    }

    // 使用者(PartyIndex=0の味方)のModelにAbilityMotion_ChildViewと、モーション用ステート"motion"を持つControllerを付ける
    void AttachActorMotion(Fixture fixture)
    {
        var animator = GetAllyTransforms(fixture.View)[0].GetComponentInChildren<Animator>();
        var controller = Spawn(new AnimatorController());
        controller.AddLayer("Base Layer");
        var stateMachine = controller.layers[0].stateMachine;
        stateMachine.AddState(IdleStateName);
        stateMachine.AddState("motion");
        animator.runtimeAnimatorController = controller;

        // 使用者のモーション要求ではアビリティ名ポップアップも出るため、AbilityNameObject_Viewを持つプレハブに差し替える
        var namePrefab = Spawn(new GameObject("AbilityNamePrefab", typeof(RectTransform)));
        var nameText = new GameObject("Text", typeof(RectTransform));
        nameText.transform.SetParent(namePrefab.transform);
        SetPrivateField(namePrefab.AddComponent<AbilityNameObject_View>(), "_nameText", nameText.AddComponent<TextMeshProUGUI>());
        SetPrivateField(fixture.View, "_abilityNameObjectPrefab", namePrefab);

        var motion = animator.gameObject.AddComponent<AbilityMotion_ChildView>();
        SetPrivateField(motion, "_animator", animator); // クローン側のAwakeはEditModeで呼ばれないことがあるため注入する
    }

    // 使用者(PartyIndex=0の味方)が1ヒットだけのモーションを要求し、NotifyHitでOnHitを流す
    static void RequestAndNotifyHit(Fixture fixture, params AbilityHitTargetDamage[] targetDamages)
    {
        fixture.AbilityMotionState.RequestMotion(new AbilityMotionRequest(GetAlly(fixture, 0).Id, "ability", "motion", new[]
        {
            new AbilityHit(targetDamages),
        }, AttributeType.None, AttackType.Melee));
        fixture.AbilityMotionState.NotifyHit();
    }

    class Fixture
    {
        public FieldCharacter_ParentView View;
        public Transform NodeRoot;
        public RectTransform AbilityNameUiRoot;
        public BattleIntro_ViewModel ViewModel;
        public HpStopperReleaseNoticeState NoticeState;
        public AbilityMotionState AbilityMotionState;
        public BattleMemberManager BattleMemberManager;
        public List<Vector3> AllySlotPositions;
        public List<Vector3> EnemySlotPositions;
        public Vector3 AllyEntryOffset;
        public float AllyEntryDuration;
    }

    Fixture CreateFixture(int allyCount, int enemyCount, int allySlotCount = -1, int enemySlotCount = -1,
        bool withIntroDirector = true, bool withEntryMotion = true, Vector2? anchoredPosition = null)
    {
        if (allySlotCount < 0) allySlotCount = allyCount;
        if (enemySlotCount < 0) enemySlotCount = enemyCount;

        // スロットごとに異なる座標を与え、i番目のキャラがi番目のスロットに対応していることを判別できるようにする
        var allySlotPositions = Enumerable.Range(0, allySlotCount).Select(i => new Vector3(i + 1, 0, 0)).ToList();
        var enemySlotPositions = Enumerable.Range(0, enemySlotCount).Select(i => new Vector3(-(i + 1), 0, 5)).ToList();
        var allyEntryOffset = new Vector3(0, 0, -10);
        var allyEntryDuration = 1.5f;

        var viewObject = Spawn(new GameObject(nameof(FieldCharacter_ParentView)));
        var view = viewObject.AddComponent<FieldCharacter_ParentView>();

        var nodeRoot = Spawn(new GameObject("NodeRoot")).transform;
        var abilityNameUiRoot = (RectTransform)Spawn(new GameObject("AbilityNameUiRoot", typeof(RectTransform))).transform;

        SetPrivateField(view, "_nodeRoot", nodeRoot);
        SetPrivateField(view, "_allyNodePrefab", CreateCharacterPrefab("AllyPrefab", withEntryMotion));
        SetPrivateField(view, "_enemyNodePrefab", CreateCharacterPrefab("EnemyPrefab", withEntryMotion));
        SetPrivateField(view, "_allySlotPositions", allySlotPositions);
        SetPrivateField(view, "_enemySlotPositions", enemySlotPositions);
        SetPrivateField(view, "_allyEntryOffset", allyEntryOffset);
        SetPrivateField(view, "_allyEntryDuration", allyEntryDuration);
        SetPrivateField(view, "_abilityNameUiRoot", abilityNameUiRoot);
        SetPrivateField(view, "_abilityNameObjectPrefab", Spawn(new GameObject("AbilityNamePrefab", typeof(RectTransform))));
        SetPrivateField(view, "_abilityNameAnchoredPosition", anchoredPosition ?? Vector2.zero);
        SetPrivateField(view, "_stopperReleaseNoticePrefab", CreateStopperReleaseNoticePrefab());

        if (withIntroDirector)
        {
            // PlayableAssetを持たないPlayableDirector。Constructのnullチェックを通すためだけに設定する
            // (TimelineそのものはEditModeでは進行しないため、シグナルの受け口は各テストから直接呼ぶ)
            SetPrivateField(view, "_introDirector", Spawn(new GameObject("BattleIntroDirector")).AddComponent<PlayableDirector>());
        }

        var battleSetupData = CreateBattleSetupData(allyCount, enemyCount);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var viewModel = new BattleIntro_ViewModel(battleMemberManager, new BattleIntroState(), battleSetupData);
        var noticeState = new HpStopperReleaseNoticeState();
        var abilityMotionState = new AbilityMotionState();

        view.Construct(viewModel, battleMemberManager, abilityMotionState, noticeState);

        // Instantiateしたクローン側のAwakeはEditModeでは呼ばれないことがあるため、
        // EntryMotion_ChildViewがAwakeでキャッシュするAnimator参照を明示的に注入しておく
        InjectAnimatorIntoEntryMotions(nodeRoot);

        return new Fixture
        {
            View = view,
            NodeRoot = nodeRoot,
            AbilityNameUiRoot = abilityNameUiRoot,
            ViewModel = viewModel,
            NoticeState = noticeState,
            AbilityMotionState = abilityMotionState,
            BattleMemberManager = battleMemberManager,
            AllySlotPositions = allySlotPositions,
            EnemySlotPositions = enemySlotPositions,
            AllyEntryOffset = allyEntryOffset,
            AllyEntryDuration = allyEntryDuration,
        };
    }

    // ルート直下にModel子オブジェクト(Animator + EntryMotion_ChildView)を持つ、キャラクタープレハブ相当のGameObjectを作る
    GameObject CreateCharacterPrefab(string name, bool withEntryMotion)
    {
        var root = Spawn(new GameObject(name));

        var model = new GameObject("Model");
        model.transform.SetParent(root.transform);
        model.transform.localPosition = ModelLocalPosition;

        if (withEntryMotion)
        {
            var animator = model.AddComponent<Animator>(); // AwakeでGetComponent<Animator>()するため、EntryMotion_ChildViewより先に追加する
            animator.runtimeAnimatorController = CreateController();
            model.AddComponent<EntryMotion_ChildView>();
        }

        return root;
    }

    GameObject CreateStopperReleaseNoticePrefab()
    {
        var prefabObj = Spawn(new GameObject("HpStopperReleaseNoticeObject", typeof(RectTransform)));

        var textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(prefabObj.transform);
        var text = textObj.AddComponent<TextMeshProUGUI>();

        var view = prefabObj.AddComponent<HpStopperReleaseNotice_View>();
        SetPrivateField(view, "_messageText", text);

        return prefabObj;
    }

    // Idle(既定)・JumpIn・Roarの3ステートを持つAnimatorControllerをインメモリ生成する(アセットファイルとしては保存しない)
    AnimatorController CreateController()
    {
        var controller = Spawn(new AnimatorController());
        controller.AddLayer("Base Layer");

        var stateMachine = controller.layers[0].stateMachine;
        stateMachine.AddState(IdleStateName); // 最初に追加したステートが既定ステートになる
        stateMachine.AddState(JumpInStateName);
        stateMachine.AddState(RoarStateName);

        return controller;
    }

    // 入場移動のTweenを明示的に完了させる。EditModeではDOTweenの更新が回らないため、
    // 到達位置の検証にはこの明示的な完了が必要になる。
    // DOTween.CompleteAll()は他のテストクラスが残したTweenまで巻き込むため、対象のTransformだけを指定して完了させる
    static void CompleteEntryTweens(Fixture fixture)
    {
        foreach (var ally in GetAllyTransforms(fixture.View))
        {
            DOTween.Complete(ally);
        }
    }

    // 敵を生成し、生成したクローンのEntryMotion_ChildViewへAnimator参照を注入する。
    // 咆哮モーションの再生を検証するテストでは、この経路で生成してから咆哮シグナルを発火させる
    static void SpawnEnemies(Fixture fixture)
    {
        fixture.View.OnEnemySpawnSignal();
        InjectAnimatorIntoEntryMotions(fixture.NodeRoot);
    }

    static void InjectAnimatorIntoEntryMotions(Transform root)
    {
        foreach (var entryMotion in root.GetComponentsInChildren<EntryMotion_ChildView>())
        {
            SetPrivateField(entryMotion, "_animator", entryMotion.GetComponent<Animator>());
        }
    }

    static List<Animator> GetEntryMotionAnimators(IReadOnlyList<Transform> characters)
    {
        return characters.Select(c => c.GetComponentInChildren<EntryMotion_ChildView>().GetComponent<Animator>()).ToList();
    }

    // Animator.Update(0f)で評価した後の現在ステートが、期待するステート名と一致することを確認する
    static void AssertCurrentState(Animator animator, string expectedStateName)
    {
        animator.Update(0f);

        Assert.AreEqual(Animator.StringToHash(expectedStateName), animator.GetCurrentAnimatorStateInfo(0).shortNameHash,
            $"ステート'{expectedStateName}'が再生されているはず");
    }

    BattleSetupData CreateBattleSetupData(int allyCount, int enemyCount)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < allyCount; i++)
        {
            var playerAsset = Spawn(ScriptableObject.CreateInstance<PlayerDataAsset>());
            playerAsset.Name = $"Player{i}";
            playerAsset.HP = 100; // 既定の0だと生成直後から戦闘不能(IsAlive=false)になるため
            playerPairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = Spawn(ScriptableObject.CreateInstance<EnemyDataAsset>());
            enemyAsset.Name = $"Enemy{i}";
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        return battleSetupData;
    }

    static CharacterStatus CreateCharacter(CharacterTeam team, int partyIndex)
    {
        var character = new CharacterStatus("id", "name", null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);
        character.PartyIndex = partyIndex;
        return character;
    }

    static List<Transform> GetAllyTransforms(FieldCharacter_ParentView view)
    {
        var field = typeof(FieldCharacter_ParentView).GetField("_allyTransforms", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "private field '_allyTransforms' が見つかりません");
        return (List<Transform>)field.GetValue(view);
    }

    static T GetPrivateField<T>(object target, string fieldName)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        return (T)field.GetValue(target);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        field.SetValue(target, value);
    }

    T Spawn<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
