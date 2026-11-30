using UnityEngine;

// ISoundPlayerの実体。RootLifeTimeScopeの子として作られ、シーンをまたいで残る。
// AudioSourceはTime.timeScaleの影響を受けないので、ポーズ中もメニューのSEが鳴る
public class SoundPlayer_View : MonoBehaviour, ISoundPlayer
{
    SoundTableDataAsset _table;
    AudioSource _bgmSource;
    AudioSource _seSource;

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
        player._seSource = CreateSource(gameObject, loop: false);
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

    public void PlaySe(SeId id)
    {
        if (_table == null || !_table.TryGetSe(id, out var sound)) return;

        _seSource.PlayOneShot(sound.Clip, sound.Volume);
    }
}
