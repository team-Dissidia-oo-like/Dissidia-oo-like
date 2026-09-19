using System;

// 1体の敵に設定するHPストッパーのマスターデータ。EnemyDataAssetのフィールドとして埋め込まれる。
// ReleaseConditionが未設定(null)なら、この敵にはHPストッパーが無いものとして扱う
// (HpStopperSetting自体はUnityが[Serializable]なクラス型フィールドをnullのまま保持しないため、
// ScriptableObject参照であるReleaseConditionのnull判定を「ストッパーの有無」の判定に兼用している)
[Serializable]
public class HpStopperSetting
{
    public int StopHp = 1; // ストッパー発動中、HPがこの値を下回らなくなる下限値
    public HpStopperReleaseCondition ReleaseCondition; // 解除条件アセット。未設定ならストッパー無し
    public string ActivationMessage; // HPが初めてStopHpに達した(=ストッパーが発動した)瞬間にプレイヤーへ表示するメッセージ
    public string ReleaseMessage; // 解除された瞬間にプレイヤーへ表示するメッセージ
}
