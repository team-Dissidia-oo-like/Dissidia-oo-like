using System;
using System.Collections.Generic;
using UnityEngine;

// BGM・SEの種類ごとの音声と音量の対応表。RootLifeTimeScopeに設定した1つのアセットを使う
[CreateAssetMenu(fileName = "SoundTable", menuName = "Scriptable Objects/Sound/SoundTableDataAsset")]
public class SoundTableDataAsset : ScriptableObject
{
    [SerializeField] List<BgmEntry> _bgms = new(); // BGMの種類ごとの音声と音量
    [SerializeField] List<SeEntry> _ses = new();   // SEの種類ごとの音声と音量

    // 登録が無い、または音声が未設定ならfalse
    public bool TryGetBgm(BgmId id, out SoundEntry sound)
    {
        sound = _bgms.Find(e => e.Id == id)?.Sound;
        return sound != null && sound.Clip != null;
    }

    // 登録が無い、または音声が未設定ならfalse
    public bool TryGetSe(SeId id, out SoundEntry sound)
    {
        sound = _ses.Find(e => e.Id == id)?.Sound;
        return sound != null && sound.Clip != null;
    }
}

[Serializable]
public class SoundEntry
{
    public AudioClip Clip; // 鳴らす音声
    [Range(0f, 1f)] public float Volume = 1f; // 音量
    [Min(0f)] public float StartOffset; // 再生を始める位置(秒)。素材の頭の無音を飛ばし、遅れて聞こえないようにする(SEだけが使う)
    [Min(0f)] public float Delay; // 鳴らす合図から何秒遅らせて鳴らすか(SEだけが使う)。演出に合わせて聞きながら調整する
}

[Serializable]
public class BgmEntry
{
    public BgmId Id; // BGMの種類
    public SoundEntry Sound; // 音声と音量
}

[Serializable]
public class SeEntry
{
    public SeId Id; // SEの種類
    public SoundEntry Sound; // 音声と音量
}
