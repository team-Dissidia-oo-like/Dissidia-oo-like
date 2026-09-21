using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using VContainer;

// 戦闘開始時の味方/敵の出現演出全体をオーケストレーションするView。
// 味方はカメラに映らない座標からスロット位置へジャンプ入場モーション(Root Motionで移動そのものを含む)で
// 入場し、敵はBattleIntroCamera_ViewによるCinemachineカメラ切り替えに合わせて出現する。
// 演出が完了したらBattleIntro_ViewModel.NotifyIntroFinished()を呼ぶ。
// また、AbilityMotionState.OnMotionRequestedを購読し、行為者のモーション再生をAbilityMotion_ChildViewへ仲介するほか、
// モーション再生開始と同時にアビリティ名ポップアップ(AbilityNameObject)を表示する。
public class FieldCharacter_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素の親(3Dフィールド上のTransform)
    [SerializeField] GameObject _allyNodePrefab; // 味方の仮オブジェクト(3Dモデル)
    [SerializeField] GameObject _enemyNodePrefab; // 敵の仮オブジェクト(3Dモデル)
    [SerializeField] List<Vector3> _allySlotPositions; // index 0 = 味方PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)
    [SerializeField] List<Vector3> _enemySlotPositions; // index 0 = 敵PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)

    [SerializeField] Vector3 _allyEntryOffset; // 味方の入場開始位置(スロット位置からこのオフセット分ずらした、カメラに映らない座標)。
                                                // ジャンプ入場モーションのRoot Motionでこの分だけ移動する想定

    [SerializeField] float _battleStartDelaySeconds = 1.5f; // カメラが既定位置へ戻り切ってから戦闘開始(NotifyIntroFinished)までの間隔(秒)

    [SerializeField] Transform _abilityNameUiRoot; // AbilityNameObjectの生成先Canvas(RectTransform)
    [SerializeField] GameObject _abilityNameObjectPrefab; // アビリティ名ポップアップのプレハブ(AbilityNameObject)
    [SerializeField] Vector2 _abilityNameAnchoredPosition; // AbilityNameObjectの表示位置(_abilityNameUiRoot基準のanchoredPosition)
    [SerializeField] float _abilityNameDisplaySeconds = 2.5f; // AbilityNameObjectを表示し続ける秒数

    [SerializeField] GameObject _stopperReleaseNoticePrefab; // HPストッパー解除通知のプレハブ(HpStopperReleaseNoticeObject)。表示先・表示位置はアビリティ名ポップアップと共用する
    [SerializeField] float _stopperReleaseNoticeSeconds = 4.5f; // HPストッパー解除通知を表示し続ける秒数
    [SerializeField] float _stopperReleaseNoticeGapSeconds = 1f; // 複数体同時解除時、1件の通知が消えてから次が表示されるまでの間隔

    readonly List<Transform> _allyTransforms = new();
    readonly List<Transform> _enemyTransforms = new();

    // 生成済みの敵オブジェクトのTransform(PartyIndex順)。EnemyStatus_ParentViewが頭上UIの追従先として参照する
    public IReadOnlyList<Transform> EnemyTransforms => _enemyTransforms;

    BattleIntro_ViewModel _viewModel;
    BattleIntroCamera_View _introCamera;
    BattleMemberManager _battleMemberManager;
    AbilityMotionState _abilityMotionState;
    HpStopperReleaseNoticeState _hpStopperReleaseNoticeState;
    int _enemyCount;
    GameObject _currentAbilityNameInstance; // 表示中のAbilityNameObject。次の表示開始時に残っていれば破棄して重複表示を防ぐ

    [Inject]
    public void Construct(BattleIntro_ViewModel viewModel, BattleIntroCamera_View introCamera, BattleMemberManager battleMemberManager, AbilityMotionState abilityMotionState, HpStopperReleaseNoticeState hpStopperReleaseNoticeState)
    {
        _viewModel = viewModel;
        _introCamera = introCamera;
        _battleMemberManager = battleMemberManager;
        _abilityMotionState = abilityMotionState;
        _hpStopperReleaseNoticeState = hpStopperReleaseNoticeState;
        _enemyCount = viewModel.EnemyCount;

        if (_allySlotPositions.Count < viewModel.AllyCount)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: _allySlotPositionsが{_allySlotPositions.Count}件しか設定されていません({viewModel.AllyCount}件必要です)。Inspectorで設定してください。");
            return;
        }
        if (_enemySlotPositions.Count < viewModel.EnemyCount)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: _enemySlotPositionsが{_enemySlotPositions.Count}件しか設定されていません({viewModel.EnemyCount}件必要です)。Inspectorで設定してください。");
            return;
        }

        for (int i = 0; i < viewModel.AllyCount; i++)
        {
            _allyTransforms.Add(CreateNode(_allyNodePrefab, _allySlotPositions[i] - _allyEntryOffset));
        }

        PlayIntroAsync().Forget();

        abilityMotionState.OnMotionRequested.Subscribe(OnMotionRequested).AddTo(this);
        hpStopperReleaseNoticeState.OnNoticeRequested.Subscribe(message => ShowStopperReleaseNoticeAsync(message).Forget()).AddTo(this);
    }

    // 味方入場→敵出現の順で演出を再生し、カメラが既定位置へ戻り切ってから_battleStartDelaySeconds秒待って
    // NotifyIntroFinished()を呼ぶ(戦闘開始のUI表示・ターン進行はこの通知を起点に始まる)
    async UniTaskVoid PlayIntroAsync()
    {
        await PlayAllyEntryAsync();
        await PlayEnemyEntryAsync();
        await UniTask.Delay(TimeSpan.FromSeconds(_battleStartDelaySeconds));
        _viewModel.NotifyIntroFinished();
    }

    // 味方をカメラに映らない開始位置からスロット位置へ全員並列にジャンプ入場させる。
    // 移動そのものもジャンプ入場モーションのRoot Motionに含まれるため、モーション再生完了を待てば移動も完了している。
    // クリップ側のRoot Motionの移動距離が実際のスロット間距離と一致するとは限らないため、
    // 各スロットのワールド座標をMatchTargetの着地先としてPlayJumpInAsyncへ渡す
    async UniTask PlayAllyEntryAsync()
    {
        var jumpInTasks = new List<UniTask>();

        for (int i = 0; i < _allyTransforms.Count; i++)
        {
            var entryMotion = _allyTransforms[i].GetComponentInChildren<EntryMotion_ChildView>();
            if (entryMotion == null) continue;

            var targetWorldPosition = _nodeRoot.TransformPoint(_allySlotPositions[i]);
            jumpInTasks.Add(entryMotion.PlayJumpInAsync(targetWorldPosition));
        }

        await UniTask.WhenAll(jumpInTasks);
    }

    // 敵0番目へのカメラズームに切り替えてから敵を全員出現させ、カメラを引いて咆哮モーションを再生し、
    // 最後にカメラを既定位置へ戻す。カメラの向き・座標はCinemachineカメラ側にあらかじめ設定済みのため
    // ここでは切り替えタイミングのみを制御する
    async UniTask PlayEnemyEntryAsync()
    {
        await _introCamera.ZoomToEnemyAsync();

        for (int i = 0; i < _enemyCount; i++)
        {
            _enemyTransforms.Add(CreateNode(_enemyNodePrefab, _enemySlotPositions[i]));
        }

        await _introCamera.PullBackAsync();

        var roarTasks = _enemyTransforms
            .Select(t => t.GetComponentInChildren<EntryMotion_ChildView>())
            .Where(entryMotion => entryMotion != null)
            .Select(entryMotion => entryMotion.PlayRoarAsync());
        await UniTask.WhenAll(roarTasks);

        await _introCamera.ReturnToDefaultAsync();
    }

    // ActorIdから行為者のTeam/PartyIndexを引き、対応するModel子オブジェクトのAbilityMotion_ChildViewへ再生を委ねる
    void OnMotionRequested(AbilityMotionRequest request)
    {
        var actor = _battleMemberManager.Characters.FirstOrDefault(c => c.Id == request.ActorId);
        if (actor == null)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: ActorId={request.ActorId} に対応するCharacterStatusが見つかりません。");
            return;
        }

        if (!TryGetTransform(actor, out var actorTransform))
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: PartyIndex={actor.PartyIndex} に対応するTransformがありません。");
            return;
        }

        var motionChildView = actorTransform.GetComponentInChildren<AbilityMotion_ChildView>();
        if (motionChildView == null)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: {actorTransform.name} 配下に{nameof(AbilityMotion_ChildView)}が見つかりません。");
            return;
        }

        motionChildView.Play(_abilityMotionState, request.MotionStateName);

        ShowAbilityNameAsync(request.AbilityName).Forget();
    }

    // CharacterStatusのTeam/PartyIndexから、対応する配置済みTransformを解決する
    public bool TryGetTransform(CharacterStatus character, out Transform transform)
    {
        var slotTransforms = character.Team == CharacterTeam.Enemy ? _enemyTransforms : _allyTransforms;
        if (character.PartyIndex >= slotTransforms.Count)
        {
            transform = null;
            return false;
        }

        transform = slotTransforms[character.PartyIndex];
        return true;
    }

    // アビリティ名ポップアップを表示し、_abilityNameDisplaySeconds秒後に破棄する。
    // 表示中に次のアビリティが実行された場合、前回のインスタンスが残ったまま重複表示されないよう即座に破棄してから表示し直す
    async UniTaskVoid ShowAbilityNameAsync(string abilityName)
    {
        if (_currentAbilityNameInstance != null)
        {
            Destroy(_currentAbilityNameInstance);
        }

        var instance = Instantiate(_abilityNameObjectPrefab, _abilityNameUiRoot);
        _currentAbilityNameInstance = instance;
        ((RectTransform)instance.transform).anchoredPosition = _abilityNameAnchoredPosition;
        instance.GetComponent<AbilityNameObject_View>().Setup(abilityName);

        await UniTask.Delay(TimeSpan.FromSeconds(_abilityNameDisplaySeconds));

        if (instance != null)
        {
            Destroy(instance);
            if (_currentAbilityNameInstance == instance)
            {
                _currentAbilityNameInstance = null;
            }
        }
    }

    // HPストッパー解除時の通知メッセージを表示する。表示先・表示位置はアビリティ名ポップアップと共用するが、
    // キュー側(HpStopperReleaseNoticeState)がNotifyNoticeFinishedを返すまで次のメッセージを発火しないため、
    // ShowAbilityNameAsyncと異なり多重起動を防ぐための即時破棄処理は不要
    async UniTaskVoid ShowStopperReleaseNoticeAsync(string message)
    {
        var instance = Instantiate(_stopperReleaseNoticePrefab, _abilityNameUiRoot);
        ((RectTransform)instance.transform).anchoredPosition = _abilityNameAnchoredPosition;
        instance.GetComponent<HpStopperReleaseNotice_View>().Setup(message);

        await UniTask.Delay(TimeSpan.FromSeconds(_stopperReleaseNoticeSeconds));
        Destroy(instance);

        // 複数体同時解除時、次のメッセージが表示され始めるまでに間を作る
        await UniTask.Delay(TimeSpan.FromSeconds(_stopperReleaseNoticeGapSeconds));

        _hpStopperReleaseNoticeState.NotifyNoticeFinished();
    }

    Transform CreateNode(GameObject prefab, Vector3 position)
    {
        var instance = Instantiate(prefab, _nodeRoot);
        instance.transform.localPosition = position;
        return instance.transform;
    }
}
