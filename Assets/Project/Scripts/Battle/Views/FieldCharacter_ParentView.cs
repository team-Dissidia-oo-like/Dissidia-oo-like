using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using R3;
using UnityEngine;
using UnityEngine.Playables;
using VContainer;

// 戦闘開始時の味方/敵の出現演出全体を仲介するView。
// 演出の進行(カメラの切り替え・各フェーズの発火タイミング・全体の尺)はTimeline(_introDirector)が持ち、
// このクラスはTimeline上のSignal Emitterから呼ばれる受け口として、コード側でしかできない処理
// (キャラクターのInstantiate・モーション再生・戦闘開始通知)だけを担当する。
// Signalの配線は、シーン上のBattleIntroDirectorに付いたSignalReceiverがInspectorで行う。
// また、AbilityMotionState.OnMotionRequestedを購読し、行為者のモーション再生をAbilityMotion_ChildViewへ仲介するほか、
// モーション再生開始と同時にアビリティ名ポップアップ(AbilityNameObject)を表示する。
// モーション中は行為者のルートTransformを狙う相手(AbilityMotionRequest.FocusTarget)へ向け、移動のAnimationEventで
// 相手の手前へ動かし、終了時に元の位置・向きへ瞬間的に戻す(D-147〜D-149)。
// キャラクターのモデルを生成したとき、モデルにBuffAura_ChildViewがあれば加護の状態を渡す(加護のオーラ。D-151)。
// AbilityMotionState.OnHitを購読し、当たった対象のモデルのHitReaction_ChildViewに被弾か戦闘不能のモーションを再生させる(D-158)。
// モーション開始時に、要求のヒット内訳に出てくる対象のTransformを行為者のAbilityEffect_ChildViewへ渡す(敵の位置に出すエフェクト。D-161)。
// 当たりで敵が倒れたら、足元に煙を出してから敵を非表示にする(#157)。
// 要求にかばう組があれば、かばうキャラをかばわれた味方の前へ動かして受けの構えをとらせ、当たりではCoverHit、
// 行為者のOnMotionEndで構えを解きながら元の位置へ動いて戻らせる(D-189・D-190)。行為者の向き直りと移動先は、かばうキャラが立つ位置にする。
public class FieldCharacter_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素の親(3Dフィールド上のTransform)
    [SerializeField] GameObject _allyNodePrefab; // 味方の仮オブジェクト(3Dモデル)
    [SerializeField] GameObject _enemyNodePrefab; // 敵の仮オブジェクト(3Dモデル)
    [SerializeField] List<Vector3> _allySlotPositions; // index 0 = 味方PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)
    [SerializeField] List<Vector3> _enemySlotPositions; // index 0 = 敵PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)

    [SerializeField] Vector3 _allyEntryOffset; // 味方の入場開始位置(スロット位置からこのオフセット分ずらした、カメラに映らない座標)
    [SerializeField] float _allyEntryDuration = 1f; // 味方が入場開始位置からスロット位置まで移動しきるのにかける秒数

    [SerializeField] PlayableDirector _introDirector; // 戦闘開始演出のTimeline(シーン上のBattleIntroDirector)

    [SerializeField] Transform _abilityNameUiRoot; // AbilityNameObjectの生成先Canvas(RectTransform)
    [SerializeField] GameObject _abilityNameObjectPrefab; // アビリティ名ポップアップのプレハブ(AbilityNameObject)
    [SerializeField] Vector2 _abilityNameAnchoredPosition; // AbilityNameObjectの表示位置(_abilityNameUiRoot基準のanchoredPosition)
    [SerializeField] float _abilityNameDisplaySeconds = 2.5f; // AbilityNameObjectを表示し続ける秒数

    [SerializeField] GameObject _stopperReleaseNoticePrefab; // HPストッパー解除通知のプレハブ(HpStopperReleaseNoticeObject)。表示先・表示位置はアビリティ名ポップアップと共用する
    [SerializeField] float _stopperReleaseNoticeSeconds = 4.5f; // HPストッパー解除通知を表示し続ける秒数
    [SerializeField] float _stopperReleaseNoticeGapSeconds = 1f; // 複数体同時解除時、1件の通知が消えてから次が表示されるまでの間隔

    [SerializeField] float _approachStopDistance = 10f; // アビリティ中の移動で、狙う相手の位置からこの距離だけ手前で止まる(ワールド座標の水平距離)
    [SerializeField] float _faceTurnSeconds = 0.1f; // モーション開始時、狙う相手の方へ向き直るのにかける秒数(0なら即座に向く)
    [SerializeField] float _trapFallbackHitSeconds = 0.5f; // 演出プレハブが未設定のトラップで、当たりを通知するまでの秒数
    [SerializeField] float _trapFallbackEndSeconds = 1f;   // 演出プレハブが未設定のトラップで、終了を通知するまでの秒数
    [SerializeField] float _effectGroundHeight = -5.38f;   // 敵の位置に出すエフェクト・トラップの演出を置く地面の高さ(ワールド座標のY)。キャラのスロットは足元より上にあるため、ルートの高さは使わない
    [SerializeField] float _coverStandDistance = 4f;      // かばうとき、かばうキャラが立つ位置の、かばわれた味方から行為者の方への距離(ワールド座標の水平距離)
    [SerializeField] float _coverMoveSeconds = 0.3f;      // かばうキャラが元の位置から立つ位置まで動くのにかける秒数
    [SerializeField] float _coverReturnSeconds = 0.5f;    // かばった後、かばうキャラが元の位置へ戻るのにかける秒数(CoverOutのクリップと同じ長さ)
    [SerializeField] GameObject _enemyDefeatEffectPrefab; // 敵を倒したとき足元に出す煙の演出(再生し終えたら自分で消えるもの)。未設定なら演出なしで消す
    [SerializeField] float _enemyHideDelaySeconds = 0.3f;  // 敵を倒したとき、煙を出してから敵を非表示にするまでの秒数(煙が広がって敵が隠れたころに消す)

    readonly List<Transform> _allyTransforms = new();
    readonly List<Transform> _enemyTransforms = new();

    // 生成済みの敵オブジェクトのTransform(PartyIndex順)。EnemyStatus_ParentViewが頭上UIの追従先として参照する
    public IReadOnlyList<Transform> EnemyTransforms => _enemyTransforms;

    BattleIntro_ViewModel _viewModel;
    BattleMemberManager _battleMemberManager;
    AbilityMotionState _abilityMotionState;
    HpStopperReleaseNoticeState _hpStopperReleaseNoticeState;
    StatusEffectManager _statusEffectManager;
    ISoundPlayer _soundPlayer;
    int _enemyCount;
    GameObject _currentAbilityNameInstance; // 表示中のAbilityNameObject。次の表示開始時に残っていれば破棄して重複表示を防ぐ
    // かばっている(または戻っている途中の)キャラのTransformごとの元の位置・向き。戻り終えたら消す(D-190)
    readonly Dictionary<Transform, (Vector3 Position, Quaternion Rotation)> _coverHomes = new();
    CharacterStatus _activeCoverer; // 今のモーションでかばっているキャラ。かばっていなければnull
    readonly HashSet<Transform> _defeatedEnemies = new(); // 撃破の演出を始めた敵。同じ敵への後続の当たりで演出を繰り返さないため

    [Inject]
    // soundPlayerは敵の咆哮のSEにだけ使う。渡されなければ鳴らさない。
    // statusEffectManagerは加護のオーラにだけ使う。渡されなければオーラを結びつけない(オーラと関係の無い既存テストが渡さないため)
    public void Construct(BattleIntro_ViewModel viewModel, BattleMemberManager battleMemberManager, AbilityMotionState abilityMotionState, HpStopperReleaseNoticeState hpStopperReleaseNoticeState, StatusEffectManager statusEffectManager = null, ISoundPlayer soundPlayer = null)
    {
        _viewModel = viewModel;
        _statusEffectManager = statusEffectManager;
        _soundPlayer = soundPlayer;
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
        if (_introDirector == null)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: _introDirectorが設定されていません。Inspectorで戦闘開始演出のPlayableDirectorを設定してください。");
            return;
        }

        for (int i = 0; i < viewModel.AllyCount; i++)
        {
            var prefab = ResolveModelPrefab(CharacterTeam.Player, i, _allyNodePrefab);
            var node = CreateNode(prefab, _allySlotPositions[i] - _allyEntryOffset);
            BindBuffAura(CharacterTeam.Player, i, node);
            _allyTransforms.Add(node);
        }

        // 以降の演出の進行は、すべてTimeline上のSignal Emitterが駆動する
        _introDirector.Play();

        abilityMotionState.OnMotionRequested.Subscribe(OnMotionRequested).AddTo(this);
        abilityMotionState.OnHit.Subscribe(OnHit).AddTo(this);
        hpStopperReleaseNoticeState.OnNoticeRequested.Subscribe(message => ShowStopperReleaseNoticeAsync(message).Forget()).AddTo(this);
    }

    // Timeline上のAllyEntryシグナルから呼ばれる。味方全員の入場モーションを再生しつつ、
    // 入場開始位置からスロット位置へDOTweenで移動させる。
    // 移動対象はキャラクターのルートTransformで、EntryMotion_ChildViewが乗っている子のModelオブジェクトではない
    // (子を動かすとTryGetTransformやダメージポップアップが参照するルートの座標とずれてしまうため)。
    // 完了は待たず、次のフェーズへ進むタイミングはTimeline上のシグナル位置が決める
    public void OnAllyEntrySignal()
    {
        for (int i = 0; i < _allyTransforms.Count; i++)
        {
            var allyTransform = _allyTransforms[i];

            var entryMotion = allyTransform.GetComponentInChildren<EntryMotion_ChildView>();
            if (entryMotion != null)
            {
                entryMotion.PlayJumpIn();
            }

            allyTransform.DOLocalMove(_allySlotPositions[i], _allyEntryDuration);
        }
    }

    // Timeline上のEnemySpawnシグナルから呼ばれる。敵を全員スロット位置にInstantiateする。
    // カメラが敵の位置へズームし切ったタイミングで発火させる想定
    public void OnEnemySpawnSignal()
    {
        if (_enemyTransforms.Count > 0) return; // Timelineのループ・再再生によるシグナルの二重発火に備える

        for (int i = 0; i < _enemyCount; i++)
        {
            var prefab = ResolveModelPrefab(CharacterTeam.Enemy, i, _enemyNodePrefab);
            var node = CreateNode(prefab, _enemySlotPositions[i]);
            BindBuffAura(CharacterTeam.Enemy, i, node);
            _enemyTransforms.Add(node);
        }
    }

    // Timeline上のEnemyRoarシグナルから呼ばれる。生成済みの敵全員の咆哮モーションを一斉に再生する
    public void OnEnemyRoarSignal()
    {
        foreach (var enemyTransform in _enemyTransforms)
        {
            var entryMotion = enemyTransform.GetComponentInChildren<EntryMotion_ChildView>();
            if (entryMotion == null) continue;

            entryMotion.PlayRoar();
            if (entryMotion.RoarSe != SeId.None) _soundPlayer?.PlaySe(entryMotion.RoarSe);
        }
    }

    // Timeline上のIntroFinishedシグナルから呼ばれる。戦闘開始(UI表示・ターン進行)はこの通知を起点に始まる
    public void OnIntroFinishedSignal()
    {
        _viewModel.NotifyIntroFinished();
    }

    // ActorIdから行為者のTeam/PartyIndexを引き、対応するModel子オブジェクトのAbilityMotion_ChildViewへ再生を委ねる
    void OnMotionRequested(AbilityMotionRequest request)
    {
        // トラップの要求(ステート名が空)は行為者のモーションを再生せず、演出を対象の位置に出す(D-159)
        if (string.IsNullOrEmpty(request.MotionStateName))
        {
            PlayTrapEffect(request);
            return;
        }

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

        // かばった後に戻っている途中のキャラが技を使うときは、戻りを打ち切って元の位置から始める(D-190)
        SnapCoverHome(actorTransform);

        // 元の位置・向きはモーション開始時に覚え、終了時にそのまま戻す
        var homePosition = actorTransform.position;
        var homeRotation = actorTransform.rotation;

        Transform focusTransform = null;
        if (request.FocusTarget != null && request.FocusTarget != actor)
        {
            TryGetTransform(request.FocusTarget, out focusTransform);
        }
        // かばうときは、かばうキャラが立つ位置へ向き直り、その手前まで寄る(かばうキャラは動いている途中のため)
        var coverStandPosition = request.Cover != null ? BeginCover(request.Cover, actorTransform) : null;
        Vector3? FocusPosition() => coverStandPosition ?? (focusTransform != null ? focusTransform.position : (Vector3?)null);
        FaceTowards(actorTransform, FocusPosition());

        var effectChildView = actorTransform.GetComponentInChildren<AbilityEffect_ChildView>();
        if (effectChildView != null)
        {
            effectChildView.SetTargets(ResolveTargetTransforms(request), ResolveAllyTransforms(actor), _nodeRoot, _effectGroundHeight);
        }

        motionChildView.Play(
            _abilityMotionState,
            request.MotionStateName,
            seconds => ApproachTarget(actorTransform, FocusPosition(), seconds),
            () =>
            {
                ReturnHome(actorTransform, homePosition, homeRotation);
                EndCover();
            });

        ShowAbilityNameAsync(request.AbilityName).Forget();
    }

    // 要求のヒット内訳に出てくる対象のTransform(重複なし、出てきた順)
    List<Transform> ResolveTargetTransforms(AbilityMotionRequest request)
    {
        var transforms = new List<Transform>();
        foreach (var target in request.Hits.SelectMany(h => h.TargetDamages).Select(d => d.Target).Distinct())
        {
            if (TryGetTransform(target, out var targetTransform)) transforms.Add(targetTransform);
        }
        return transforms;
    }

    // 行為者と同じチームで、モーション開始の時点で生きているキャラ(行為者を含む)のTransform。OnPlayEffectAtAlliesで使う
    List<Transform> ResolveAllyTransforms(CharacterStatus actor)
    {
        var transforms = new List<Transform>();
        foreach (var character in _battleMemberManager.Characters.Where(c => c.Team == actor.Team && c.IsAlive))
        {
            if (TryGetTransform(character, out var characterTransform)) transforms.Add(characterTransform);
        }
        return transforms;
    }

    // トラップの演出プレハブを、当たる対象それぞれの足元に生成する。当たり・終了の通知は最初の1つだけが行う。
    // プレハブが無いトラップは演出なしで、決めた秒数の後に当たりと終了だけを通知する
    void PlayTrapEffect(AbilityMotionRequest request)
    {
        // 技名が空の要求(HPストッパー解除時の全回復)は技名表示を出さない(同時に出る解除通知と重ならないように)
        if (!string.IsNullOrEmpty(request.AbilityName)) ShowAbilityNameAsync(request.AbilityName).Forget();

        var targets = request.Hits.SelectMany(h => h.TargetDamages).Select(d => d.Target).Distinct().ToList();
        var notifier = (TrapEffect_View)null;
        if (request.EffectPrefab != null)
        {
            foreach (var target in targets)
            {
                if (!TryGetTransform(target, out var targetTransform)) continue;
                var position = targetTransform.position;
                position.y = _effectGroundHeight;
                var instance = Instantiate(request.EffectPrefab, position, targetTransform.rotation, _nodeRoot);
                var view = instance.GetComponent<TrapEffect_View>();
                if (view == null)
                {
                    Debug.LogWarning($"{nameof(FieldCharacter_ParentView)}: トラップの演出プレハブ {request.EffectPrefab.name} に{nameof(TrapEffect_View)}がありません。");
                    continue;
                }
                view.Bind(_abilityMotionState, notifier == null);
                notifier ??= view;
            }
        }

        if (notifier == null)
        {
            NotifyTrapWithoutEffectAsync(request.Hits.Count).Forget();
        }
    }

    async UniTaskVoid NotifyTrapWithoutEffectAsync(int hitCount)
    {
        var token = this.GetCancellationTokenOnDestroy();
        await UniTask.Delay(TimeSpan.FromSeconds(_trapFallbackHitSeconds), cancellationToken: token);
        for (var i = 0; i < hitCount; i++) _abilityMotionState.NotifyHit();
        await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0f, _trapFallbackEndSeconds - _trapFallbackHitSeconds)), cancellationToken: token);
        _abilityMotionState.NotifyMotionFinished();
    }

    // 当たりごとに、対象のモデルで被弾か戦闘不能のモーションを再生する。
    // OnHitが流れる時点でHPへの反映は済んでいるので、IsAliveで「この当たりで倒れたか」が分かる(D-158)
    void OnHit(IReadOnlyList<AbilityHitTargetDamage> targetDamages)
    {
        foreach (var targetDamage in targetDamages)
        {
            if (targetDamage.IsHeal) continue; // 回復は被弾でも戦闘不能でもないので、リアクションのモーションを再生しない
            if (!TryGetTransform(targetDamage.Target, out var targetTransform)) continue;

            // 敵はこの当たりで倒れたら、煙を出して非表示にする(敵には戦闘不能のモーションが無いため。#157)
            if (targetDamage.Target.Team == CharacterTeam.Enemy && !targetDamage.Target.IsAlive)
            {
                DefeatEnemyAsync(targetTransform).Forget();
                continue;
            }

            // かばっている間の当たりでは、被弾ではなく受けて押される動きをとる(倒れたら戦闘不能)
            if (targetDamage.Target == _activeCoverer && targetDamage.Target.IsAlive)
            {
                var coverMotion = targetTransform.GetComponentInChildren<CoverMotion_ChildView>();
                if (coverMotion != null)
                {
                    coverMotion.PlayHit();
                    continue;
                }
            }

            var hitReaction = targetTransform.GetComponentInChildren<HitReaction_ChildView>();
            if (hitReaction == null) continue;

            if (targetDamage.Target.IsAlive)
            {
                hitReaction.PlayDamaged();
            }
            else
            {
                hitReaction.PlayDown();
            }
        }
    }

    // 倒した敵の足元に煙を出し、_enemyHideDelaySeconds秒後に敵を非表示にする。頭上UIは追従先が消えたのを見て自分で消える。
    // 1体につき1回だけ行う
    async UniTaskVoid DefeatEnemyAsync(Transform enemyTransform)
    {
        if (!_defeatedEnemies.Add(enemyTransform)) return;

        if (_enemyDefeatEffectPrefab != null)
        {
            var position = enemyTransform.position;
            position.y = _effectGroundHeight;
            Instantiate(_enemyDefeatEffectPrefab, position, Quaternion.identity, _nodeRoot);
        }

        await UniTask.Delay(TimeSpan.FromSeconds(_enemyHideDelaySeconds), cancellationToken: this.GetCancellationTokenOnDestroy());
        if (enemyTransform != null) enemyTransform.gameObject.SetActive(false);
    }

    // 行為者のルートTransformを狙う相手(の位置)の方へ水平に向き直らせる。
    // 相手が無い、または真上・真下など水平方向が決まらないときは向き直らない(LookRotationにゼロベクトルを渡せないため)
    void FaceTowards(Transform actorTransform, Vector3? focusPosition)
    {
        if (focusPosition == null) return;

        var direction = focusPosition.Value - actorTransform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        var lookRotation = Quaternion.LookRotation(direction);
        if (_faceTurnSeconds <= 0f)
        {
            actorTransform.rotation = lookRotation;
            return;
        }
        actorTransform.DORotateQuaternion(lookRotation, _faceTurnSeconds);
    }

    // 移動のAnimationEvent(OnApproachTarget)から呼ばれる。狙う相手(の位置)の_approachStopDistanceだけ手前へ、seconds秒かけて移動する。
    // 高さは行為者の今の高さのまま(ジャンプなどの上下はクリップ側の動きに任せる)
    void ApproachTarget(Transform actorTransform, Vector3? focusPosition, float seconds)
    {
        if (focusPosition == null) return;

        var direction = focusPosition.Value - actorTransform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        var destination = focusPosition.Value - direction.normalized * _approachStopDistance;
        destination.y = actorTransform.position.y;
        actorTransform.DOMove(destination, seconds);
    }

    // OnMotionEnd(NotifyMotionFinishedより前)から呼ばれる。動いている途中のTweenを止め、位置・向きを代入で瞬間的に戻す(D-149)
    void ReturnHome(Transform actorTransform, Vector3 homePosition, Quaternion homeRotation)
    {
        actorTransform.DOKill();
        actorTransform.position = homePosition;
        actorTransform.rotation = homeRotation;
    }

    // かばうキャラを、かばわれた味方から行為者の方へ_coverStandDistanceだけ寄った位置へ動かし、行為者の方を向かせて受けの構えに入らせる。
    // 戻っている途中ならそこから動かす(元の位置は最初にかばったときのものを使い続ける)。立つ位置を返す(解決できなければnull)
    Vector3? BeginCover(AbilityCover cover, Transform actorTransform)
    {
        if (!TryGetTransform(cover.Coverer, out var covererTransform) || !TryGetTransform(cover.Covered, out var coveredTransform)) return null;

        if (!_coverHomes.ContainsKey(covererTransform))
        {
            _coverHomes[covererTransform] = (covererTransform.position, covererTransform.rotation);
        }
        covererTransform.DOKill();

        var direction = actorTransform.position - coveredTransform.position;
        direction.y = 0f;
        var standPosition = coveredTransform.position;
        if (direction.sqrMagnitude > 0.0001f)
        {
            standPosition += direction.normalized * _coverStandDistance;
            covererTransform.DORotateQuaternion(Quaternion.LookRotation(direction), _coverMoveSeconds);
        }
        standPosition.y = _coverHomes[covererTransform].Position.y;
        covererTransform.DOMove(standPosition, _coverMoveSeconds);

        var coverMotion = covererTransform.GetComponentInChildren<CoverMotion_ChildView>();
        if (coverMotion != null) coverMotion.PlayIn();

        _activeCoverer = cover.Coverer;
        return standPosition;
    }

    // 行為者のOnMotionEndから呼ばれる。かばうキャラに構えを解かせながら元の位置・向きへ動かして戻す。
    // ターン進行はこの戻りを待たない(D-190)。かばった当たりで倒れたキャラは、倒れたまま瞬間的に元の位置へ戻す
    void EndCover()
    {
        var coverer = _activeCoverer;
        _activeCoverer = null;
        if (coverer == null || !TryGetTransform(coverer, out var covererTransform)) return;
        if (!_coverHomes.TryGetValue(covererTransform, out var home)) return;

        if (!coverer.IsAlive)
        {
            SnapCoverHome(covererTransform);
            return;
        }

        var coverMotion = covererTransform.GetComponentInChildren<CoverMotion_ChildView>();
        if (coverMotion != null) coverMotion.PlayOut();

        covererTransform.DOKill();
        covererTransform.DORotateQuaternion(home.Rotation, _coverReturnSeconds);
        covererTransform.DOMove(home.Position, _coverReturnSeconds)
            .OnComplete(() => _coverHomes.Remove(covererTransform));
    }

    // かばった後に戻っている途中なら、戻りを打ち切って元の位置・向きへ瞬間的に置く。戻っていなければ何もしない
    void SnapCoverHome(Transform characterTransform)
    {
        if (!_coverHomes.TryGetValue(characterTransform, out var home)) return;

        characterTransform.DOKill();
        characterTransform.position = home.Position;
        characterTransform.rotation = home.Rotation;
        _coverHomes.Remove(characterTransform);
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

    // 指定した陣営・PartyIndexのキャラのModelPrefabを返す。
    // 該当キャラが見つからない、またはModelPrefabが未設定(null)なら、陣営ごとの既定プレハブ(defaultPrefab)を返す
    GameObject ResolveModelPrefab(CharacterTeam team, int partyIndex, GameObject defaultPrefab)
    {
        var character = _battleMemberManager.Characters.FirstOrDefault(c => c.Team == team && c.PartyIndex == partyIndex);
        return character != null && character.ModelPrefab != null ? character.ModelPrefab : defaultPrefab;
    }

    // 生成したモデルにBuffAura_ChildViewがあれば、そのキャラの加護の状態を渡す。オーラを持たないモデルでは何もしない
    void BindBuffAura(CharacterTeam team, int partyIndex, Transform node)
    {
        if (_statusEffectManager == null) return;

        var buffAura = node.GetComponentInChildren<BuffAura_ChildView>(true);
        if (buffAura == null) return;

        var character = _battleMemberManager.Characters.FirstOrDefault(c => c.Team == team && c.PartyIndex == partyIndex);
        if (character == null) return;

        buffAura.Bind(_statusEffectManager.GetBuffState(character.Id));
    }

    Transform CreateNode(GameObject prefab, Vector3 position)
    {
        var instance = Instantiate(prefab, _nodeRoot);
        instance.transform.localPosition = position;
        return instance.transform;
    }
}
