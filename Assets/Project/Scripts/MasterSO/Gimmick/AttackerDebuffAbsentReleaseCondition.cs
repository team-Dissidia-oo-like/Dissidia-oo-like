using UnityEngine;

// 攻撃したキャラに、指定したデバフが付いていなければ満たす解除条件。攻撃の種類は見ないので、
// 属性・攻撃タイプの解除条件と同じ段に並べて(AND)使う(例: 粘性オイルの付いていない味方の近接物理攻撃)
[CreateAssetMenu(fileName = "AttackerDebuffAbsentReleaseCondition", menuName = "Scriptable Objects/Gimmick/AttackerDebuffAbsentReleaseCondition")]
public class AttackerDebuffAbsentReleaseCondition : HpStopperReleaseCondition
{
    [SerializeField] DebuffDataAsset _debuff; // 攻撃者に付いていたら解除しないデバフ

    public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack)
    {
        // デバフの設定し忘れで常に解除されるのを避けるため、未設定なら解除しない(他の解除条件の「未設定なら解除しない」に合わせる)
        if (_debuff == null) return false;
        return attack.AttackerBuffState == null || !attack.AttackerBuffState.HasDebuff(_debuff.Id);
    }
}
