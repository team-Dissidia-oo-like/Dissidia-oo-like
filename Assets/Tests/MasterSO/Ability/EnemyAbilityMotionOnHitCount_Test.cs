using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// 敵のアビリティはどれも、MotionStateNameのステートが持つアニメーションクリップのOnHitイベントの数が、
// そのアビリティのAttackCountと一致していることの検証(少ないとダメージが反映されずに消えるため)。
// 実アセットの読み込みのみで、書き換えは行わない。
// 根拠: チケット#412本文「検証フィードバックによる修正(2026-11-29)」
//
// 設計書(チケット本文)に無い前提・決め方:
// - 「どの敵のどのアビリティか」は、Addressable配下のEnemyDataAssetのAbilitiesから決める(実際に戦闘で使われる組)。
//   Abilitiesが空のEnemyDataAsset(中身が未設定の枠)は対象外。どの敵からも参照されていないアビリティは使われないので対象外
// - 敵のAnimatorは、実行時(FieldCharacter_ParentView → AbilityMotion_ChildView.Play)と同じく、
//   ModelPrefab配下のAbilityMotion_ChildViewと同じGameObjectのAnimatorとする。ステートはその0番レイヤー
//   (Playがレイヤー0を指定するため)から、サブステートマシンも含めて名前で探す
// - 段階ごとにステートを変えるアビリティ(VoltageTiered/BuffConditional)の段階側のステートは、本文の対象
//   (MotionStateName)に含めない。現在、敵にそうしたアビリティは無い
public class EnemyAbilityMotionOnHitCount_Test
{
    const string EnemyDataFolder = "Assets/Project/Addressable/CharacterData";
    const string OnHitFunctionName = nameof(AbilityMotion_ChildView.OnHit);
    const string LionFbxPath = "Assets/Project/3dModel/origin/lion.fbx";
    const string RampagePath = "Assets/Project/Addressable/BattleData/Abilities/Enemies/Lion/暴れ狂う.asset";

    // アビリティを1つ以上持つEnemyDataAssetのパス
    static IEnumerable<string> EnemyPaths()
    {
        return AssetDatabase.FindAssets("t:EnemyDataAsset", new[] { EnemyDataFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .Where(path =>
            {
                var enemy = AssetDatabase.LoadAssetAtPath<EnemyDataAsset>(path);
                return enemy != null && enemy.Abilities.Any(a => a != null);
            })
            .OrderBy(path => path);
    }

    static IEnumerable<TestCaseData> EnemyCases()
    {
        return EnemyPaths().Select(path => new TestCaseData(path)
            .SetName($"{{m}}({System.IO.Path.GetFileNameWithoutExtension(path)})"));
    }

    // 敵とその敵が使うアビリティの組(パスで渡す。アセットの参照をテストの発見時から持ち越さないため)
    static IEnumerable<TestCaseData> EnemyAbilityCases()
    {
        foreach (var enemyPath in EnemyPaths())
        {
            var enemy = AssetDatabase.LoadAssetAtPath<EnemyDataAsset>(enemyPath);
            foreach (var ability in enemy.Abilities.Where(a => a != null).Distinct())
            {
                var abilityPath = AssetDatabase.GetAssetPath(ability);
                yield return new TestCaseData(enemyPath, abilityPath)
                    .SetName($"{{m}}({System.IO.Path.GetFileNameWithoutExtension(enemyPath)}_{ability.name})");
            }
        }
    }

    static EnemyDataAsset LoadEnemy(string path)
    {
        var enemy = AssetDatabase.LoadAssetAtPath<EnemyDataAsset>(path);
        Assert.IsNotNull(enemy, $"敵のデータが読み込めないとこのテストの意味がないため: {path}");
        return enemy;
    }

    static AbilityDataAsset LoadAbility(string path)
    {
        var ability = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(path);
        Assert.IsNotNull(ability, $"アビリティが読み込めないとこのテストの意味がないため: {path}");
        return ability;
    }

    // 実行時にアビリティのモーションを再生するAnimatorのAnimatorController
    static AnimatorController ResolveController(EnemyDataAsset enemy)
    {
        Assert.IsNotNull(enemy.ModelPrefab, $"{enemy.name}: ModelPrefabが未設定");
        var motionView = enemy.ModelPrefab.GetComponentInChildren<AbilityMotion_ChildView>(true);
        Assert.IsNotNull(motionView, $"{enemy.name}: ModelPrefab配下にAbilityMotion_ChildViewが無い");
        var animator = motionView.GetComponent<Animator>();
        Assert.IsNotNull(animator, $"{enemy.name}: AbilityMotion_ChildViewと同じGameObjectにAnimatorが無い");
        var controller = animator.runtimeAnimatorController as AnimatorController;
        Assert.IsNotNull(controller, $"{enemy.name}: AnimatorにAnimatorControllerが設定されていない");
        return controller;
    }

    static AnimatorState FindState(AnimatorStateMachine stateMachine, string stateName)
    {
        foreach (var child in stateMachine.states)
        {
            if (child.state.name == stateName) return child.state;
        }
        foreach (var child in stateMachine.stateMachines)
        {
            var found = FindState(child.stateMachine, stateName);
            if (found != null) return found;
        }
        return null;
    }

    static AnimatorState ResolveState(EnemyDataAsset enemy, AbilityDataAsset ability)
    {
        var controller = ResolveController(enemy);
        Assert.IsNotEmpty(controller.layers, $"{controller.name}: レイヤーが無い");
        var state = FindState(controller.layers[0].stateMachine, ability.MotionStateName);
        Assert.IsNotNull(state, $"{controller.name}の0番レイヤーに、{ability.name}のMotionStateName「{ability.MotionStateName}」のステートが無い");
        return state;
    }

    static AnimationClip ResolveClip(EnemyDataAsset enemy, AbilityDataAsset ability)
    {
        var state = ResolveState(enemy, ability);
        var clip = state.motion as AnimationClip;
        Assert.IsNotNull(clip, $"ステート「{state.name}」のモーションがアニメーションクリップではない(未設定、またはBlendTree)");
        return clip;
    }

    static int CountOnHit(AnimationClip clip)
    {
        return AnimationUtility.GetAnimationEvents(clip).Count(e => e.functionName == OnHitFunctionName);
    }

    // 前提: 検証する敵とアビリティの組が1つ以上見つかる(以降のテストが空振りしていないことの確認)
    [Test]
    public void 前提_敵とアビリティの組が1つ以上見つかる()
    {
        Assert.IsNotEmpty(EnemyAbilityCases().ToList());
    }

    // 前提: 暴れ狂うを使う敵が1体以上いる(暴れ狂うのテストが組の一覧から漏れていないことの確認)
    [Test]
    public void 前提_暴れ狂うを使う敵がいる()
    {
        var rampage = LoadAbility(RampagePath);

        Assert.IsTrue(EnemyPaths().Any(path => LoadEnemy(path).Abilities.Contains(rampage)));
    }

    // アビリティを持つ敵はどれも、モーションを再生するAnimator(AbilityMotion_ChildViewと同じGameObject)にAnimatorControllerが設定されている
    [TestCaseSource(nameof(EnemyCases))]
    public void 敵のモデルのAnimatorにAnimatorControllerが設定されている(string enemyPath)
    {
        Assert.IsNotNull(ResolveController(LoadEnemy(enemyPath)));
    }

    // 敵のAnimatorControllerの0番レイヤーに、アビリティのMotionStateNameと同名のステートがある
    [TestCaseSource(nameof(EnemyAbilityCases))]
    public void 敵のAnimatorControllerにMotionStateNameのステートがある(string enemyPath, string abilityPath)
    {
        Assert.IsNotNull(ResolveState(LoadEnemy(enemyPath), LoadAbility(abilityPath)));
    }

    // MotionStateNameのステートのモーションはアニメーションクリップである(OnHitイベントを数えられる)
    [TestCaseSource(nameof(EnemyAbilityCases))]
    public void MotionStateNameのステートのモーションがアニメーションクリップである(string enemyPath, string abilityPath)
    {
        Assert.IsNotNull(ResolveClip(LoadEnemy(enemyPath), LoadAbility(abilityPath)));
    }

    // MotionStateNameのステートのクリップのOnHitイベントの数が、アビリティのAttackCountと一致する(多くても少なくても失敗)
    [TestCaseSource(nameof(EnemyAbilityCases))]
    public void MotionStateNameのクリップのOnHitの数がAttackCountと一致する(string enemyPath, string abilityPath)
    {
        var ability = LoadAbility(abilityPath);
        var clip = ResolveClip(LoadEnemy(enemyPath), ability);

        Assert.AreEqual(ability.AttackCount, CountOnHit(clip), $"{ability.name}のクリップ「{clip.name}」");
    }

    // 暴れ狂う(7回攻撃)のステートAbareru_7は、lion.fbx内のAbareru_7クリップを使う(あばれるのAbareruクリップを流用しない)
    [Test]
    public void 暴れ狂うのステートはlion_fbxのAbareru_7クリップを使う()
    {
        var rampage = LoadAbility(RampagePath);
        var enemyPath = EnemyPaths().First(path => LoadEnemy(path).Abilities.Contains(rampage));
        var clip = ResolveClip(LoadEnemy(enemyPath), rampage);

        Assert.AreEqual("Abareru_7", clip.name);
        Assert.AreEqual(LionFbxPath, AssetDatabase.GetAssetPath(clip));
    }
}
