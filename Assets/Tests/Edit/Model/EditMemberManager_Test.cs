using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

[TestFixture]
public class EditMemberManager_Test
{
    EditMemberManager _editMemberManager;
    PlayerDataAsset _playerA;
    PlayerDataAsset _playerB;
    PlayerDataAsset _playerC;

    [SetUp]
    public void SetUp()
    {
        _editMemberManager = new EditMemberManager(new CharacterDatabase());
        _playerA = ScriptableObject.CreateInstance<PlayerDataAsset>();
        _playerB = ScriptableObject.CreateInstance<PlayerDataAsset>();
        _playerC = ScriptableObject.CreateInstance<PlayerDataAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_playerA);
        Object.DestroyImmediate(_playerB);
        Object.DestroyImmediate(_playerC);
    }

    //全枠が埋まっているときは3件がそのまま返る
    [Test]
    public void CreateSortiePlayerMembers_全枠が埋まっていると3件すべて返る()
    {
        SetSlots(_playerA, _playerB, _playerC);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(3, result.Count);
    }

    //全枠が埋まっているときは位置が0,1,2のまま変わらない
    [Test]
    public void CreateSortiePlayerMembers_全枠が埋まっているときpositionは0から2のまま()
    {
        SetSlots(_playerA, _playerB, _playerC);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, result.Select(pair => pair._position).ToArray());
    }

    //全枠が空のときは0件になる(Submitのガードが発動する条件)
    [Test]
    public void CreateSortiePlayerMembers_全枠が空だと0件が返る()
    {
        SetSlots(null, null, null);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(0, result.Count);
    }

    //先頭だけ空のとき、空を除いた2件が元の並び順で返る
    [Test]
    public void CreateSortiePlayerMembers_先頭だけ空だと残り2件が元の順で返る()
    {
        SetSlots(null, _playerB, _playerC);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        CollectionAssert.AreEqual(new[] { _playerB, _playerC }, result.Select(pair => pair._playerData).ToArray());
    }

    //先頭だけ空のとき、残りのpositionが0,1に詰め直される
    [Test]
    public void CreateSortiePlayerMembers_先頭だけ空だとpositionが0から詰め直される()
    {
        SetSlots(null, _playerB, _playerC);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        CollectionAssert.AreEqual(new[] { 0, 1 }, result.Select(pair => pair._position).ToArray());
    }

    //真ん中だけ空のとき、空を除いた2件が元の並び順で返る
    [Test]
    public void CreateSortiePlayerMembers_真ん中だけ空だと残り2件が元の順で返る()
    {
        SetSlots(_playerA, null, _playerC);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        CollectionAssert.AreEqual(new[] { _playerA, _playerC }, result.Select(pair => pair._playerData).ToArray());
    }

    //真ん中だけ空のとき、後ろの要素のpositionが2から1へ詰まって欠番が出ない
    [Test]
    public void CreateSortiePlayerMembers_真ん中だけ空だとpositionが欠番なく0と1になる()
    {
        SetSlots(_playerA, null, _playerC);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        CollectionAssert.AreEqual(new[] { 0, 1 }, result.Select(pair => pair._position).ToArray());
    }

    //末尾だけ空のとき、空を除いた2件が元の並び順で返る
    [Test]
    public void CreateSortiePlayerMembers_末尾だけ空だと残り2件が元の順で返る()
    {
        SetSlots(_playerA, _playerB, null);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        CollectionAssert.AreEqual(new[] { _playerA, _playerB }, result.Select(pair => pair._playerData).ToArray());
    }

    //末尾だけ空のとき、positionは0,1のまま(詰める必要がない側の境界)
    [Test]
    public void CreateSortiePlayerMembers_末尾だけ空だとpositionは0と1()
    {
        SetSlots(_playerA, _playerB, null);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        CollectionAssert.AreEqual(new[] { 0, 1 }, result.Select(pair => pair._position).ToArray());
    }

    //先頭と真ん中が空で末尾だけ埋まっているとき、1件だけ返りpositionが0になる
    [Test]
    public void CreateSortiePlayerMembers_末尾だけ埋まっていると1件でpositionは0()
    {
        SetSlots(null, null, _playerC);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(1, result.Count);
        Assert.AreSame(_playerC, result[0]._playerData);
        Assert.AreEqual(0, result[0]._position);
    }

    //先頭だけ埋まっているとき、1件だけ返りpositionが0になる
    [Test]
    public void CreateSortiePlayerMembers_先頭だけ埋まっていると1件でpositionは0()
    {
        SetSlots(_playerA, null, null);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(1, result.Count);
        Assert.AreSame(_playerA, result[0]._playerData);
        Assert.AreEqual(0, result[0]._position);
    }

    //CharacterFrameが1つも無い(PlayerMembersが空リスト)ときも例外なく0件が返る
    [Test]
    public void CreateSortiePlayerMembers_PlayerMembersが空リストだと0件が返る()
    {
        _editMemberManager.RecalculateMembers(new List<HomeElement>());

        var result = _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(0, result.Count);
    }

    //RecalculateMembersを一度も呼んでいない初期状態でも例外なく0件が返る
    [Test]
    public void CreateSortiePlayerMembers_初期状態でも0件が返る()
    {
        var result = _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(0, result.Count);
    }

    //結果にnullの枠が1件も含まれない(Battle側のNullReferenceExceptionの原因)
    [Test]
    public void CreateSortiePlayerMembers_結果にplayerDataがnullの要素を含まない()
    {
        SetSlots(null, _playerB, null);

        var result = _editMemberManager.CreateSortiePlayerMembers();

        Assert.IsTrue(result.All(pair => pair._playerData != null));
    }

    //CharacterSelect画面のグレーアウト判定が依存するPlayerMembersは、呼び出し後も空の枠を含む3件のまま変わらない
    [Test]
    public void CreateSortiePlayerMembers_呼んでもPlayerMembersの件数は変わらない()
    {
        SetSlots(null, _playerB, _playerC);

        _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(3, _editMemberManager.PlayerMembers.CurrentValue.Count);
    }

    //呼び出し後もPlayerMembersの各要素のplayerDataとpositionが元の(空の枠を含む)ままである
    [Test]
    public void CreateSortiePlayerMembers_呼んでもPlayerMembersの中身は変わらない()
    {
        SetSlots(null, _playerB, _playerC);

        _editMemberManager.CreateSortiePlayerMembers();

        var members = _editMemberManager.PlayerMembers.CurrentValue;
        CollectionAssert.AreEqual(new PlayerDataAsset[] { null, _playerB, _playerC }, members.Select(pair => pair._playerData).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, members.Select(pair => pair._position).ToArray());
    }

    //呼び出し後もPlayerMembersのリスト参照自体が差し替わらない
    [Test]
    public void CreateSortiePlayerMembers_呼んでもPlayerMembersのリスト参照は同じ()
    {
        SetSlots(null, _playerB, _playerC);
        var before = _editMemberManager.PlayerMembers.CurrentValue;

        _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreSame(before, _editMemberManager.PlayerMembers.CurrentValue);
    }

    //PlayerMembersは通知を発火しない(購読しているUIを再描画させない)
    [Test]
    public void CreateSortiePlayerMembers_呼んでもPlayerMembersの通知は発火しない()
    {
        SetSlots(null, _playerB, _playerC);
        int notifyCount = 0;
        using var subscription = _editMemberManager.PlayerMembers.Skip(1).Subscribe(_ => notifyCount++);

        _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(0, notifyCount);
    }

    //呼ぶたびに新しいリストインスタンスが返る
    [Test]
    public void CreateSortiePlayerMembers_呼ぶたびに別のリストが返る()
    {
        SetSlots(_playerA, _playerB, _playerC);

        var first = _editMemberManager.CreateSortiePlayerMembers();
        var second = _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreNotSame(first, second);
    }

    //返ったリストを書き換えてもPlayerMembers本体にも次回の結果にも影響しない
    [Test]
    public void CreateSortiePlayerMembers_返ったリストを書き換えてもPlayerMembersに影響しない()
    {
        SetSlots(_playerA, _playerB, _playerC);

        var result = _editMemberManager.CreateSortiePlayerMembers();
        result.Clear();

        Assert.AreEqual(3, _editMemberManager.PlayerMembers.CurrentValue.Count);
        Assert.AreEqual(3, _editMemberManager.CreateSortiePlayerMembers().Count);
    }

    //枠の編集後に再度呼ぶと、その時点の最新の枠の状態が反映される(古い結果をキャッシュしない)
    [Test]
    public void CreateSortiePlayerMembers_枠を編集した後に呼ぶと最新の状態が反映される()
    {
        SetSlots(null, null, null);
        Assert.AreEqual(0, _editMemberManager.CreateSortiePlayerMembers().Count, "前提: 最初は0件");

        SetSlots(_playerA, null, null);
        var result = _editMemberManager.CreateSortiePlayerMembers();

        Assert.AreEqual(1, result.Count);
    }

    //Back/EnemyFrame/Submitなど、CharacterFrame以外のHomeElementが混ざっていても味方枠だけが対象になる
    [Test]
    public void CreateSortiePlayerMembers_CharacterFrame以外の要素が混ざっていても味方枠だけが対象になる()
    {
        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        try
        {
            var homeElements = new List<HomeElement>
            {
                new HomeElement(EditMenuElementType.Back, 0),
                new HomeElement(EditMenuElementType.CharacterFrame, 1, playerDataAsset: null),
                new HomeElement(EditMenuElementType.CharacterFrame, 2, playerDataAsset: _playerB),
                new HomeElement(EditMenuElementType.CharacterFrame, 3, playerDataAsset: null),
                new HomeElement(EditMenuElementType.EnemyFrame, 4, enemyDataAsset: enemy),
                new HomeElement(EditMenuElementType.Submit, 5),
            };
            _editMemberManager.RecalculateMembers(homeElements);

            var result = _editMemberManager.CreateSortiePlayerMembers();

            Assert.AreEqual(1, result.Count);
            Assert.AreSame(_playerB, result[0]._playerData);
            Assert.AreEqual(0, result[0]._position);
        }
        finally
        {
            Object.DestroyImmediate(enemy);
        }
    }

    //敵側(EnemyMembers)は出撃用の変換の影響を受けない
    [Test]
    public void CreateSortiePlayerMembers_呼んでもEnemyMembersは変わらない()
    {
        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        try
        {
            _editMemberManager.RecalculateMembers(new List<HomeElement>
            {
                new HomeElement(EditMenuElementType.CharacterFrame, 1),
                new HomeElement(EditMenuElementType.EnemyFrame, 2, enemyDataAsset: enemy),
            });
            var before = _editMemberManager.EnemyMembers.CurrentValue;

            _editMemberManager.CreateSortiePlayerMembers();

            Assert.AreSame(before, _editMemberManager.EnemyMembers.CurrentValue);
            Assert.AreEqual(1, _editMemberManager.EnemyMembers.CurrentValue.Count);
        }
        finally
        {
            Object.DestroyImmediate(enemy);
        }
    }

    //Home画面と同じ形(Back + CharacterFrame)のHomeElementsを組み立て、指定の枠の埋まり具合でPlayerMembersを更新する
    void SetSlots(params PlayerDataAsset[] slotPlayers)
    {
        var homeElements = new List<HomeElement> { new HomeElement(EditMenuElementType.Back, 0) };
        for(int i = 0; i < slotPlayers.Length; i++)
        {
            homeElements.Add(new HomeElement(EditMenuElementType.CharacterFrame, i + 1, playerDataAsset: slotPlayers[i]));
        }
        _editMemberManager.RecalculateMembers(homeElements);
    }
}
