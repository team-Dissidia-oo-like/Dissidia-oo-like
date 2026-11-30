using System;

// 音を鳴らす窓口。実体はRootLifeTimeScopeが登録するSoundPlayer_Viewで、シーンをまたいで残る
public interface ISoundPlayer
{
    // BGMを切り替える。すでに同じ曲が流れていれば頭出しせずそのまま続ける
    void PlayBgm(BgmId id);

    // SEを1回鳴らす。前のSEが鳴っていても重ねて鳴らす
    // SoundTableのDelayで遅らせている間に戻り値をDisposeすると、鳴らすのをやめる(鳴り始めた後は止めない)
    IDisposable PlaySe(SeId id);
}
