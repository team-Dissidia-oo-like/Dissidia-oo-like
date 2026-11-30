using System;
using System.Collections.Generic;
using R3;
using UnityEngine;

// ISoundPlayerの実体。RootLifeTimeScopeの子として作られ、シーンをまたいで残る。
// AudioSourceはTime.timeScaleの影響を受けないので、ポーズ中もメニューのSEが鳴る
public class SoundPlayer_View : MonoBehaviour, ISoundPlayer
{
    SoundTableDataAsset _table;
    AudioSource _bgmSource;

    // SEの再生に使うAudioSource。頭の無音を飛ばす(再生位置を指定できる)ためPlayOneShotは使わず、空きが無ければ足して重ねて鳴らす
    readonly List<AudioSource> _seSources = new();

    public static SoundPlayer_View Create(Transform parent, SoundTableDataAsset table)
    {
        if (table == null)
        {
            Debug.LogWarning($"{nameof(SoundPlayer_View)}: {nameof(SoundTableDataAsset)}が未設定のため、BGM・SEは鳴りません。");
        }

        var gameObject = new GameObject(nameof(SoundPlayer_View));
        gameObject.transform.SetParent(parent);
        var player = gameObject.AddComponent<SoundPlayer_View>();
        player._table = table;
        player._bgmSource = CreateSource(gameObject, loop: true);
        return player;
    }

    static AudioSource CreateSource(GameObject gameObject, bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        return source;
    }

    public void PlayBgm(BgmId id)
    {
        if (_table == null || !_table.TryGetBgm(id, out var sound)) return;
        if (_bgmSource.isPlaying && _bgmSource.clip == sound.Clip) return;

        _bgmSource.clip = sound.Clip;
        _bgmSource.volume = sound.Volume;
        _bgmSource.Play();
    }

    public IDisposable PlaySe(SeId id)
    {
        if (_table == null || !_table.TryGetSe(id, out var sound)) return Disposable.Empty;

        var source = GetIdleSeSource();
        source.clip = sound.Clip;
        source.volume = sound.Volume;
        source.time = Mathf.Min(sound.StartOffset, sound.Clip.length * 0.99f);

        if (sound.Delay <= 0f)
        {
            source.Play();
            return Disposable.Empty;
        }

        // 待っている間もisPlayingはtrueなので、鳴り始めるまで他のSEに使い回されない
        double startTime = AudioSettings.dspTime + sound.Delay;
        source.PlayScheduled(startTime);
        return Disposable.Create(() =>
        {
            if (source != null && AudioSettings.dspTime < startTime) source.Stop();
        });
    }

    AudioSource GetIdleSeSource()
    {
        foreach (var source in _seSources)
        {
            if (!source.isPlaying) return source;
        }

        var added = CreateSource(gameObject, loop: false);
        _seSources.Add(added);
        return added;
    }
}
