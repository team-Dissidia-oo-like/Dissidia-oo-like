using System.Collections.Generic;
using UnityEngine;

// 技のエフェクト(刀にまとう風・水、技ごとの風や水の刃など)の生成と破棄を担当するView。
// AbilityMotion_ChildViewと同じく、キャラクタープレハブのAnimatorと同一GameObjectにアタッチする。
// クリップに置いたAnimationEvent OnPlayEffect で生成し、OnMotionEnd で生成したものをまとめて破棄する(D-150)。
// OnMotionEndはAbilityMotion_ChildViewも受け取る(AnimationEventは同名メソッドを持つ全コンポーネントに届く)が、
// こちらは見た目の後始末だけなので、どちらが先に呼ばれても困らない。
public class AbilityEffect_ChildView : MonoBehaviour
{
    readonly List<GameObject> _spawnedEffects = new();

    // AnimationEventから呼ぶ。
    // objectReferenceParameter: 生成するエフェクトのプレハブ
    // stringParameter: 付け先の子Transformの名前(刀のボーン名など)。空ならこのGameObject自身に付ける
    // プレハブのローカル位置・回転は付け先から見た値として使う(付け先ごとの向きの合わせ込みはプレハブ側で行う)
    public void OnPlayEffect(AnimationEvent animationEvent)
    {
        var prefab = animationEvent.objectReferenceParameter as GameObject;
        if (prefab == null)
        {
            Debug.LogWarning($"{nameof(AbilityEffect_ChildView)}({name}): OnPlayEffectのObject引数にプレハブが設定されていません。");
            return;
        }

        var parent = ResolveParent(animationEvent.stringParameter);
        if (parent == null)
        {
            Debug.LogWarning($"{nameof(AbilityEffect_ChildView)}({name}): 付け先 \"{animationEvent.stringParameter}\" が見つかりません。{prefab.name}を生成しません。");
            return;
        }

        _spawnedEffects.Add(Instantiate(prefab, parent, false));
    }

    // AnimationEventから呼ぶ(再生終了時に1回)。この技で生成したエフェクトをまとめて破棄する
    public void OnMotionEnd()
    {
        foreach (var effect in _spawnedEffects)
        {
            if (effect != null) Destroy(effect);
        }
        _spawnedEffects.Clear();
    }

    Transform ResolveParent(string parentName)
    {
        if (string.IsNullOrEmpty(parentName)) return transform;

        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == parentName) return child;
        }
        return null;
    }
}
