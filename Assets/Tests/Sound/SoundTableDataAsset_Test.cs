using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using NUnit.Framework;
using UnityEngine;

// SoundTableDataAsset(IDごとの音声と音量)の引き当てを検証する。根拠: ticket-416 実装方針「再生の窓口」
[TestFixture]
public class SoundTableDataAsset_Test
{
    List<UnityEngine.Object> _created;
    SoundTableDataAsset _table;

    [SetUp]
    public void SetUp()
    {
        _created = new List<UnityEngine.Object>();
        _table = ScriptableObject.CreateInstance<SoundTableDataAsset>();
        _created.Add(_table);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
        }
    }

    // ---- BGM ----

    // 登録したBGMは、その音声と音量で引ける
    [Test]
    public void TryGetBgm_登録した音声と音量が引ける()
    {
        var clip = CreateClip();
        Register("_bgms", BgmId.Battle, clip, 0.5f);

        bool found = _table.TryGetBgm(BgmId.Battle, out var sound);

        Assert.IsTrue(found);
        Assert.AreSame(clip, sound.Clip);
        Assert.AreEqual(0.5f, sound.Volume);
    }

    // 複数登録されていても、IDに合うBGMが引ける
    [TestCase(BgmId.Edit)]
    [TestCase(BgmId.Battle)]
    public void TryGetBgm_複数の登録からIDに合うものが引ける(BgmId id)
    {
        var clips = new Dictionary<BgmId, AudioClip> { { BgmId.Edit, CreateClip() }, { BgmId.Battle, CreateClip() } };
        foreach (var pair in clips)
        {
            Register("_bgms", pair.Key, pair.Value, 1f);
        }

        Assert.IsTrue(_table.TryGetBgm(id, out var sound));
        Assert.AreSame(clips[id], sound.Clip);
    }

    // 1件も登録が無ければfalse
    [Test]
    public void TryGetBgm_1件も登録が無ければfalse()
    {
        Assert.IsFalse(_table.TryGetBgm(BgmId.Edit, out _));
    }

    // そのIDの登録が無ければfalse
    [Test]
    public void TryGetBgm_IDの登録が無ければfalse()
    {
        Register("_bgms", BgmId.Edit, CreateClip(), 1f);

        Assert.IsFalse(_table.TryGetBgm(BgmId.Battle, out _));
    }

    // 登録があってもClipが未設定ならfalse
    [Test]
    public void TryGetBgm_Clipが未設定ならfalse()
    {
        Register("_bgms", BgmId.Edit, null, 1f);

        Assert.IsFalse(_table.TryGetBgm(BgmId.Edit, out _));
    }

    // ---- SE ----

    // 登録したSEは、その音声と音量で引ける
    [Test]
    public void TryGetSe_登録した音声と音量が引ける()
    {
        var clip = CreateClip();
        Register("_ses", SeId.Heal, clip, 0.25f);

        bool found = _table.TryGetSe(SeId.Heal, out var sound);

        Assert.IsTrue(found);
        Assert.AreSame(clip, sound.Clip);
        Assert.AreEqual(0.25f, sound.Volume);
    }

    // 音量0で登録されたSEも、登録はあるので引ける
    [Test]
    public void TryGetSe_音量0でも引ける()
    {
        Register("_ses", SeId.Heal, CreateClip(), 0f);

        Assert.IsTrue(_table.TryGetSe(SeId.Heal, out var sound));
        Assert.AreEqual(0f, sound.Volume);
    }

    // 複数登録されていても、IDに合うSEが引ける
    [TestCase(SeId.CursorMove)]
    [TestCase(SeId.Confirm)]
    [TestCase(SeId.Cancel)]
    [TestCase(SeId.LionRoar)]
    [TestCase(SeId.DamageToEnemy)]
    [TestCase(SeId.DamageToAlly)]
    [TestCase(SeId.Heal)]
    public void TryGetSe_複数の登録からIDに合うものが引ける(SeId id)
    {
        var clips = new Dictionary<SeId, AudioClip>();
        foreach (SeId each in Enum.GetValues(typeof(SeId)))
        {
            if (each == SeId.None) continue;
            clips[each] = CreateClip();
            Register("_ses", each, clips[each], 1f);
        }

        Assert.IsTrue(_table.TryGetSe(id, out var sound));
        Assert.AreSame(clips[id], sound.Clip);
    }

    // 登録の無いNoneはfalse
    [Test]
    public void TryGetSe_登録の無いNoneはfalse()
    {
        Register("_ses", SeId.CursorMove, CreateClip(), 1f);

        Assert.IsFalse(_table.TryGetSe(SeId.None, out _));
    }

    // 1件も登録が無ければfalse
    [Test]
    public void TryGetSe_1件も登録が無ければfalse()
    {
        Assert.IsFalse(_table.TryGetSe(SeId.Confirm, out _));
    }

    // 登録があってもClipが未設定ならfalse
    [Test]
    public void TryGetSe_Clipが未設定ならfalse()
    {
        Register("_ses", SeId.Confirm, null, 1f);

        Assert.IsFalse(_table.TryGetSe(SeId.Confirm, out _));
    }

    // Clipが未設定の登録が他にあっても、Clipのある登録は引ける
    [Test]
    public void TryGetSe_他の登録のClipが未設定でも引ける()
    {
        Register("_ses", SeId.Confirm, null, 1f);
        Register("_ses", SeId.Cancel, CreateClip(), 1f);

        Assert.IsTrue(_table.TryGetSe(SeId.Cancel, out _));
    }

    // ---- helpers ----

    AudioClip CreateClip()
    {
        var clip = AudioClip.Create("test", 1, 1, 44100, false);
        _created.Add(clip);
        return clip;
    }

    // 登録のフィールドはprivateのSerializeFieldなので、リフレクションで1件足す
    void Register(string listName, object id, AudioClip clip, float volume)
    {
        var field = typeof(SoundTableDataAsset).GetField(listName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(field, $"{listName}が見つからない");

        var list = (IList)field.GetValue(_table);
        if (list == null)
        {
            list = (IList)Activator.CreateInstance(field.FieldType);
            field.SetValue(_table, list);
        }

        var entryType = field.FieldType.GetGenericArguments()[0];
        var entry = FormatterServices.GetUninitializedObject(entryType);
        var soundField = FindField(entryType, "Sound");
        var sound = FormatterServices.GetUninitializedObject(soundField.FieldType);
        FindField(soundField.FieldType, "Clip").SetValue(sound, clip);
        FindField(soundField.FieldType, "Volume").SetValue(sound, volume);
        FindField(entryType, "Id").SetValue(entry, id);
        soundField.SetValue(entry, sound);
        list.Add(entry);
    }

    // 公開フィールド・自動実装プロパティ・_始まりのフィールドのどれで実装されていても値を入れられるようにする
    static FieldInfo FindField(Type type, string name)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        var field = type.GetField(name, flags)
            ?? type.GetField($"<{name}>k__BackingField", flags)
            ?? type.GetField("_" + char.ToLowerInvariant(name[0]) + name.Substring(1), flags);
        Assert.IsNotNull(field, $"{type.Name}の{name}が見つからない");
        return field;
    }
}
