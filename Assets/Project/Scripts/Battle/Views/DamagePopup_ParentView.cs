using System.Collections.Generic;
using R3;
using UnityEngine;
using VContainer;

// AbilityMotionState.OnHit/OnMotionFinishedを購読し、対象キャラクターごとにDamagePopup_Viewを生成する。
// 表示位置は対象キャラクターのフィールド上ワールド座標(FieldCharacter_ParentView.AllyTransforms/EnemyTransforms)を
// 生成する瞬間に1回だけWorldToCanvasUtilityでCanvasのローカル座標に変換して決める(味方・敵とも同じロジック)。
// ポップアップは短命な表示のため、EnemyStatus_ChildViewのような毎フレーム追従は行わない。
public class DamagePopup_ParentView : MonoBehaviour
{
    [SerializeField] RectTransform _canvasRectTransform; // ポップアップの生成先Canvas RootのRectTransform
    [SerializeField] Camera _worldCamera; // ワールド座標→スクリーン座標変換に使うカメラ
    [SerializeField] GameObject _damagePopupPrefab; // DamagePopup_Viewを持つプレハブ
    [SerializeField] Vector3 _headOffset; // 対象キャラクターの頭上に浮かせるワールド座標オフセット

    FieldCharacter_ParentView _fieldCharacterParentView;
    int _pendingHitCount; // 直近のRequestMotionのヒット数。2以上の場合のみ終了時合計を表示する判定に使う

    [Inject]
    public void Construct(AbilityMotionState abilityMotionState, FieldCharacter_ParentView fieldCharacterParentView)
    {
        _fieldCharacterParentView = fieldCharacterParentView;

        abilityMotionState.OnMotionRequested.Subscribe(r => _pendingHitCount = r.Hits.Count).AddTo(this);
        abilityMotionState.OnHit.Subscribe(OnHit).AddTo(this);
        abilityMotionState.OnMotionFinished.Subscribe(OnMotionFinished).AddTo(this);
    }

    void OnHit(IReadOnlyList<AbilityHitTargetDamage> targetDamages)
    {
        foreach (var targetDamage in targetDamages)
        {
            SpawnPopup(targetDamage.Target, targetDamage.Damage, playJumpAnimation: true);
        }
    }

    void OnMotionFinished(IReadOnlyList<AbilityHitTargetDamage> totalByTarget)
    {
        if (_pendingHitCount < 2) return; // 単発は終了時合計を表示しない

        foreach (var targetDamage in totalByTarget)
        {
            SpawnPopup(targetDamage.Target, targetDamage.Damage, playJumpAnimation: false);
        }
    }

    void SpawnPopup(CharacterStatus target, int damage, bool playJumpAnimation)
    {
        var transforms = target.Team == CharacterTeam.Enemy ? _fieldCharacterParentView.EnemyTransforms : _fieldCharacterParentView.AllyTransforms;
        if (target.PartyIndex >= transforms.Count)
        {
            Debug.LogError($"{nameof(DamagePopup_ParentView)}: PartyIndex={target.PartyIndex} に対応するTransformがありません。");
            return;
        }

        var localPoint = WorldToCanvasUtility.Convert(transforms[target.PartyIndex].position + _headOffset, _worldCamera, _canvasRectTransform);

        var instance = Instantiate(_damagePopupPrefab, _canvasRectTransform);
        ((RectTransform)instance.transform).anchoredPosition = localPoint;
        instance.GetComponent<DamagePopup_View>().Setup(damage, playJumpAnimation);
    }
}
