using System;
using System.Collections.Generic;
using R3;
using UnityEngine;
using VContainer;

// AbilityMotionState.OnHit/OnMotionFinishedを購読し、対象キャラクターごとにDamagePopup_Viewを生成する。
// 表示位置は対象キャラクターのフィールド上ワールド座標(FieldCharacter_ParentView.TryGetTransform)を
// 生成する瞬間に1回だけWorldToCanvasUtilityでCanvasのローカル座標に変換して決める(味方・敵とも同じロジック)。
// ポップアップは短命な表示のため、EnemyStatus_ChildViewのような毎フレーム追従は行わない。
// ヒットごとの単発ダメージと終了時の合計ダメージはプレハブ・表示位置を分けて扱う。
public class DamagePopup_ParentView : MonoBehaviour
{
    [SerializeField] RectTransform _canvasRectTransform; // ポップアップの生成先Canvas RootのRectTransform
    [SerializeField] Camera _worldCamera; // ワールド座標→スクリーン座標変換に使うカメラ

    [SerializeField] GameObject _hitDamagePopupPrefab; // 単発ヒットごとのダメージポップアップ(跳ねる演出あり)
    [SerializeField] Vector3 _hitHeadOffset; // 単発ダメージの頭上オフセット
    [SerializeField] float _hitPositionJitterRange = 0.3f; // 単発ダメージの生成位置のX/Yに加えるランダムなブレの範囲(連続ヒットで重ならないように)

    [SerializeField] GameObject _criticalHitDamagePopupPrefab; // クリティカルのヒットのダメージポップアップ(大きな黄色の数字。跳ねる演出あり。D-219)
    [SerializeField] Vector3 _criticalHitHeadOffset; // クリティカルのダメージの頭上オフセット

    [SerializeField] GameObject _weaknessHitDamagePopupPrefab; // 属性弱点を突いたヒットのダメージポップアップ(通常と色・文言で区別する。跳ねる演出あり。D-225)
    [SerializeField] Vector3 _weaknessHitHeadOffset; // 弱点を突いたダメージの頭上オフセット
    [SerializeField] Vector3 _weaknessWithCriticalOffset = new Vector3(0.8f, 0f, 0f); // 同じヒットがクリティカルと弱点の両方に当たったとき、弱点用の生成位置にさらに足すずらし量(両方が重ならないように)

    [SerializeField] GameObject _healPopupPrefab; // 回復ヒットごとの回復量ポップアップ(緑の数字。跳ねる演出あり)
    [SerializeField] Vector3 _healHeadOffset; // 回復量の頭上オフセット

    [SerializeField] GameObject _totalDamagePopupPrefab; // 終了時の合計ダメージポップアップ(跳ねる演出なし)
    [SerializeField] Vector3 _totalHeadOffset; // 合計ダメージの頭上オフセット

    FieldCharacter_ParentView _fieldCharacterParentView;
    TotalDamagePopupState _totalDamagePopupState;
    int _pendingHitCount; // 直近のRequestMotionのヒット数。2以上の場合のみ終了時合計を表示する判定に使う

    [Inject]
    public void Construct(AbilityMotionState abilityMotionState, FieldCharacter_ParentView fieldCharacterParentView, TotalDamagePopupState totalDamagePopupState)
    {
        _fieldCharacterParentView = fieldCharacterParentView;
        _totalDamagePopupState = totalDamagePopupState;

        abilityMotionState.OnMotionRequested.Subscribe(r => _pendingHitCount = r.Hits.Count).AddTo(this);
        abilityMotionState.OnHit.Subscribe(OnHit).AddTo(this);
        abilityMotionState.OnMotionFinished.Subscribe(OnMotionFinished).AddTo(this);
    }

    void OnHit(IReadOnlyList<AbilityHitTargetDamage> targetDamages)
    {
        foreach (var targetDamage in targetDamages)
        {
            var jitter = new Vector3(UnityEngine.Random.Range(-_hitPositionJitterRange, _hitPositionJitterRange), UnityEngine.Random.Range(-_hitPositionJitterRange, _hitPositionJitterRange));
            // 回復は計算した回復量をそのまま出す(満タンの対象や最大HPで頭打ちになる場合も同じ)
            if (targetDamage.IsHeal)
            {
                SpawnPopup(targetDamage.Target, targetDamage.Damage, _healPopupPrefab, _healHeadOffset + jitter, null);
                continue;
            }

            // クリティカルのヒットはクリティカル用、弱点を突いたヒットは弱点用のポップアップで出す(終了時の合計には印を付けない。D-219・D-225)。
            // 両方に当たったヒットは両方とも出し、弱点用の生成位置をずらして重ならないようにする
            if (targetDamage.IsCritical)
            {
                SpawnPopup(targetDamage.Target, targetDamage.Damage, _criticalHitDamagePopupPrefab, _criticalHitHeadOffset + jitter, null);
            }
            if (targetDamage.IsWeakness)
            {
                var separation = targetDamage.IsCritical ? _weaknessWithCriticalOffset : Vector3.zero;
                SpawnPopup(targetDamage.Target, targetDamage.Damage, _weaknessHitDamagePopupPrefab, _weaknessHitHeadOffset + separation + jitter, null);
            }
            if (!targetDamage.IsCritical && !targetDamage.IsWeakness)
            {
                SpawnPopup(targetDamage.Target, targetDamage.Damage, _hitDamagePopupPrefab, _hitHeadOffset + jitter, null);
            }
        }
    }

    void OnMotionFinished(IReadOnlyList<AbilityHitTargetDamage> totalByTarget)
    {
        if (_pendingHitCount < 2) return; // 単発は終了時合計を表示しない

        foreach (var targetDamage in totalByTarget)
        {
            _totalDamagePopupState.NotifySpawned();
            SpawnPopup(targetDamage.Target, targetDamage.Damage, _totalDamagePopupPrefab, _totalHeadOffset, _totalDamagePopupState.NotifyDisappeared);
        }
    }

    void SpawnPopup(CharacterStatus target, int damage, GameObject prefab, Vector3 headOffset, Action onDisappeared)
    {
        if (!_fieldCharacterParentView.TryGetTransform(target, out var targetTransform))
        {
            Debug.LogError($"{nameof(DamagePopup_ParentView)}: PartyIndex={target.PartyIndex} に対応するTransformがありません。");
            onDisappeared?.Invoke(); // Transform無しで生成自体を諦める場合も、NotifySpawnedと対にするため呼んでおく
            return;
        }

        var localPoint = WorldToCanvasUtility.Convert(targetTransform.position + headOffset, _worldCamera, _canvasRectTransform);

        var instance = Instantiate(prefab, _canvasRectTransform);
        ((RectTransform)instance.transform).anchoredPosition = localPoint;
        instance.GetComponent<DamagePopup_View>().Setup(damage, onDisappeared);
    }
}
