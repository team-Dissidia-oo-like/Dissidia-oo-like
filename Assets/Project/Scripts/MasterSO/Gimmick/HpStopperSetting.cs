using System;

// 1体の敵に設定するHPストッパーのマスターデータ。EnemyDataAssetのフィールドとして埋め込まれる。
// ReleaseConditionsが空(null要素しか無い場合も含む)なら、この段は無いものとして扱う
// (HpStopperSetting自体はUnityが[Serializable]なクラス型フィールドをnullのまま保持しないため、
// ScriptableObject参照である解除条件の有無を「段の有無」の判定に兼用している)
[Serializable]
public class HpStopperSetting
{
    public int StopHp = 1; // ストッパー発動中、HPがこの値を下回らなくなる下限値
    public HpStopperReleaseCondition[] ReleaseConditions = Array.Empty<HpStopperReleaseCondition>(); // 解除条件アセット。すべて満たしたときだけ解除する(AND。D-283)
    public float DefenseMultiplier = 1f; // 止まっている間、素の防御力に掛ける倍率。1なら変えない(D-284)
    public string ActivationMessage; // HPが初めてStopHpに達した(=ストッパーが発動した)瞬間にプレイヤーへ表示するメッセージ
    public string ReleaseMessage; // 解除された瞬間にプレイヤーへ表示するメッセージ
}
