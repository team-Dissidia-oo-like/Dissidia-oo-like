using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 技のエフェクト(刀にまとう風・水、技ごとの風や水の刃など)の生成と破棄を担当するView。
// AbilityMotion_ChildViewと同じく、キャラクタープレハブのAnimatorと同一GameObjectにアタッチする。
// クリップに置いたAnimationEvent OnPlayEffect で生成し、OnMotionEnd で生成したものをまとめて破棄する(D-150)。
// OnMotionEndはAbilityMotion_ChildViewも受け取る(AnimationEventは同名メソッドを持つ全コンポーネントに届く)が、
// こちらは見た目の後始末だけなので、どちらが先に呼ばれても困らない。
// 敵の位置に出すエフェクトは、モーション開始時にFieldCharacter_ParentViewから当たる対象を受け取り、
// OnPlayEffectAtTargets(対象ごと)・OnPlayEffectToTargets(付け先から対象へ伸ばす)・OnPlayEffectAcrossTargets(対象の列に並べる)で生成する(D-161)。
// これらは使い手の子ではなくワールド(キャラを並べている親)の子として生成する。使い手はモーション終了時に元の向きへ瞬間的に戻るため(D-149)
public class AbilityEffect_ChildView : MonoBehaviour
{
    readonly List<GameObject> _spawnedEffects = new();
    readonly List<Transform> _targets = new();
    readonly List<Transform> _allies = new(); // 使い手と同じチームの生きているキャラ(使い手を含む)。OnPlayEffectAtAlliesで使う
    Transform _worldParent;
    float _groundHeight;
    CancellationTokenSource _rowCancellation; // 列に順に出している途中でモーションが終わったら、残りを出さない

    // モーション開始時にFieldCharacter_ParentViewが呼ぶ。この技が当たる対象と、使い手の味方(生きているキャラ。使い手を含む)、
    // 敵の位置に出すエフェクトの親・地面の高さ(ワールド座標のY)を受け取る
    public void SetTargets(IEnumerable<Transform> targets, IEnumerable<Transform> allies, Transform worldParent, float groundHeight)
    {
        _targets.Clear();
        _targets.AddRange(targets.Where(t => t != null));
        _allies.Clear();
        _allies.AddRange((allies ?? Enumerable.Empty<Transform>()).Where(t => t != null));
        _worldParent = worldParent;
        _groundHeight = groundHeight;
    }

    // AnimationEventから呼ぶ。
    // objectReferenceParameter: 生成するエフェクトのプレハブ
    // stringParameter: 付け先の子Transformの、このGameObjectからの相対パス(transform.Findで引ける形。刀のボーンなど)。空ならこのGameObject自身に付ける
    //   名前ではなくパスにしているのは、FBXには刀のボーンと刀のメッシュのように同じ名前のノードがあり、名前では取り違えるため
    // プレハブのローカル位置・回転は付け先から見た値として使う(付け先ごとの向きの合わせ込みはプレハブ側で行う)
    public void OnPlayEffect(AnimationEvent animationEvent)
    {
        if (!TryGetPrefab(animationEvent, nameof(OnPlayEffect), out var prefab)) return;

        var parent = ResolveParent(animationEvent.stringParameter);
        if (parent == null)
        {
            Debug.LogWarning($"{nameof(AbilityEffect_ChildView)}({name}): 付け先 \"{animationEvent.stringParameter}\" が見つかりません。{prefab.name}を生成しません。");
            return;
        }

        _spawnedEffects.Add(Instantiate(prefab, parent, false));
    }

    // AnimationEventから呼ぶ。対象ごとに、対象の足元(地面の高さ)へ、使い手から対象へ向く水平の向きで生成する。
    // objectReferenceParameter: 生成するエフェクトのプレハブ。落ちてくる・上空に出るといった動きや高さはプレハブ側で作る
    public void OnPlayEffectAtTargets(AnimationEvent animationEvent)
    {
        if (!TryGetPrefab(animationEvent, nameof(OnPlayEffectAtTargets), out var prefab)) return;

        foreach (var target in _targets)
        {
            var position = OnGround(target.position);
            Spawn(prefab, position, HorizontalRotation(position - transform.position));
        }
    }

    // AnimationEventから呼ぶ。OnPlayEffectAtTargetsの味方版。使い手の味方それぞれ(生きているキャラ。使い手を含む)の足元(地面の高さ)へ、
    // 使い手の向き(狙う相手の方)で生成する。ミラージュスワップのように、対象ではない味方にも効果が及ぶ技の演出に使う
    // objectReferenceParameter: 生成するエフェクトのプレハブ
    public void OnPlayEffectAtAllies(AnimationEvent animationEvent)
    {
        if (!TryGetPrefab(animationEvent, nameof(OnPlayEffectAtAllies), out var prefab)) return;

        var rotation = HorizontalRotation(transform.forward);
        foreach (var ally in _allies)
        {
            Spawn(prefab, OnGround(ally.position), rotation);
        }
    }

    // AnimationEventから呼ぶ。付け先から対象それぞれへ向けて生成し、対象までの距離に合わせて+Z方向に拡大する。
    // objectReferenceParameter: 生成するエフェクトのプレハブ(EffectReachを付ける)
    // stringParameter: 付け先の子Transformの相対パス(OnPlayEffectと同じ)。位置はイベントが来た瞬間の付け先の位置で、その後は付いていかない
    public void OnPlayEffectToTargets(AnimationEvent animationEvent)
    {
        if (!TryGetPrefab(animationEvent, nameof(OnPlayEffectToTargets), out var prefab)) return;

        var reach = prefab.GetComponent<EffectReach>();
        if (reach == null)
        {
            Debug.LogWarning($"{nameof(AbilityEffect_ChildView)}({name}): {prefab.name}に{nameof(EffectReach)}がありません。生成しません。");
            return;
        }

        var origin = ResolveParent(animationEvent.stringParameter);
        if (origin == null)
        {
            Debug.LogWarning($"{nameof(AbilityEffect_ChildView)}({name}): 付け先 \"{animationEvent.stringParameter}\" が見つかりません。{prefab.name}を生成しません。");
            return;
        }

        var from = reach.DropToGround ? OnGround(origin.position) : origin.position;
        foreach (var target in _targets)
        {
            var to = reach.DropToGround ? OnGround(target.position) : target.position;
            var direction = to - from;
            if (direction.sqrMagnitude < 0.0001f) continue;

            var rotation = reach.DropToGround ? HorizontalRotation(direction) : Quaternion.LookRotation(direction);
            var instance = Spawn(prefab, from, rotation);
            var scale = instance.transform.localScale;
            scale.z *= direction.magnitude / reach.Length;
            instance.transform.localScale = scale;
        }
    }

    // AnimationEventから呼ぶ。対象の列の後ろに、左右の端+余白の幅を覆う数だけ部品を並べる。中央の部品から外へ順に出す(D-162)。
    // 並べる向きは、使い手から対象の中央への向きに直交する横方向。
    // objectReferenceParameter: 部品のプレハブ(EffectRowを付ける)
    public void OnPlayEffectAcrossTargets(AnimationEvent animationEvent)
    {
        if (!TryGetPrefab(animationEvent, nameof(OnPlayEffectAcrossTargets), out var prefab)) return;
        if (_targets.Count == 0) return;

        var row = prefab.GetComponent<EffectRow>();
        if (row == null)
        {
            Debug.LogWarning($"{nameof(AbilityEffect_ChildView)}({name}): {prefab.name}に{nameof(EffectRow)}がありません。生成しません。");
            return;
        }

        var center = OnGround(_targets.Aggregate(Vector3.zero, (sum, t) => sum + t.position) / _targets.Count);
        var rotation = HorizontalRotation(center - transform.position);
        var forward = rotation * Vector3.forward;
        var right = rotation * Vector3.right;

        // 対象を横方向に並べ直したときの左右の端
        var sides = _targets.Select(t => Vector3.Dot(t.position - center, right)).ToList();
        var left = sides.Min() - row.EdgeMargin;
        var rightEdge = sides.Max() + row.EdgeMargin;

        var step = Mathf.Max(0.01f, row.SegmentWidth - row.Overlap);
        var count = Mathf.Max(1, Mathf.CeilToInt((rightEdge - left) / step));
        var rowCenter = center + right * ((left + rightEdge) / 2f) + forward * row.BackOffset;

        var offsets = Enumerable.Range(0, count)
            .Select(i => (i - (count - 1) / 2f) * step)
            .OrderBy(Mathf.Abs)
            .ToList();

        _rowCancellation ??= new CancellationTokenSource();
        SpawnRowAsync(prefab, offsets.Select(o => rowCenter + right * o).ToList(), rotation, row.IntervalSeconds, _rowCancellation.Token).Forget();
    }

    // AnimationEventから呼ぶ(再生終了時に1回)。この技で生成したエフェクトをまとめて破棄する
    public void OnMotionEnd()
    {
        _rowCancellation?.Cancel();
        _rowCancellation?.Dispose();
        _rowCancellation = null;

        foreach (var effect in _spawnedEffects)
        {
            if (effect != null) Destroy(effect);
        }
        _spawnedEffects.Clear();
    }

    void OnDestroy()
    {
        _rowCancellation?.Cancel();
        _rowCancellation?.Dispose();
    }

    async UniTaskVoid SpawnRowAsync(GameObject prefab, List<Vector3> positions, Quaternion rotation, float intervalSeconds, CancellationToken cancellation)
    {
        for (var i = 0; i < positions.Count; i++)
        {
            if (i > 0 && intervalSeconds > 0f)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(intervalSeconds), cancellationToken: cancellation).SuppressCancellationThrow();
            }
            if (cancellation.IsCancellationRequested || this == null) return;
            Spawn(prefab, positions[i], rotation);
        }
    }

    GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        var instance = Instantiate(prefab, position, rotation, _worldParent);
        _spawnedEffects.Add(instance);
        return instance;
    }

    bool TryGetPrefab(AnimationEvent animationEvent, string eventName, out GameObject prefab)
    {
        prefab = animationEvent.objectReferenceParameter as GameObject;
        if (prefab != null) return true;

        Debug.LogWarning($"{nameof(AbilityEffect_ChildView)}({name}): {eventName}のObject引数にプレハブが設定されていません。");
        return false;
    }

    Vector3 OnGround(Vector3 position) => new(position.x, _groundHeight, position.z);

    // 水平方向が決まらない(真上・真下・ゼロ)ときは使い手の向きを使う
    Quaternion HorizontalRotation(Vector3 direction)
    {
        direction.y = 0f;
        return direction.sqrMagnitude < 0.0001f
            ? Quaternion.Euler(0f, transform.eulerAngles.y, 0f)
            : Quaternion.LookRotation(direction);
    }

    Transform ResolveParent(string parentPath) =>
        string.IsNullOrEmpty(parentPath) ? transform : transform.Find(parentPath);
}
