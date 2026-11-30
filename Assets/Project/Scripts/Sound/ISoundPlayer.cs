// 音を鳴らす窓口。実体はRootLifeTimeScopeが登録するSoundPlayer_Viewで、シーンをまたいで残る
public interface ISoundPlayer
{
    // BGMを切り替える。すでに同じ曲が流れていれば頭出しせずそのまま続ける
    void PlayBgm(BgmId id);

    // SEを1回鳴らす。前のSEが鳴っていても重ねて鳴らす
    void PlaySe(SeId id);
}
