using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// EXチャージのテストが共有する部品。戦闘ごとに1つの ExChargeManager と、それが購読する AbilityMotionState を持つ。
// 設定の既定値は仕様の数値(行動+20・最大HPの1%につき+1・1回の上限+30・下限は最大HPの5%・開始時は必要量の50%)。
//
// 根拠: Spec-Documents main システム/EXチャージ.md「ゲームとしての仕様」「登場クラス」、設計判断/EXチャージ.md D-259〜D-263
//
// 設計書から決めきれず、こう仮定した点(名前は設計書のものに合わせ、書かれていない細部は AbilityUseManager に倣った):
// - ExChargeManager は new ExChargeManager(ExChargeSettingsDataAsset settings, AbilityMotionState abilityMotionState) で作り、
//   コンストラクタで abilityMotionState.OnMotionFinished を購読する(D-261)
// - ExChargeManager.GetCharge(string characterId, AbilityDataAsset ability) は int? を返す。チャージの要らない(ChargeRequired=0)アビリティはnull
//   (AbilityUseManager.GetRemaining と同じ形)
// - ExChargeManager.NotifyAbilityUsed(CharacterStatus actor, AbilityDataAsset ability) (D-262)
// - ExChargeSettingsDataAsset は ScriptableObject で、数値は次の public フィールド
//   ActionCharge(行動の量)・DamageChargePerHpPercent(被ダメージの係数: 最大HPの1%あたり)・MaxDamageCharge(1回の上限)・
//   MinDamageHpPercent(下限: 最大HPに対する%)・InitialChargeRatio(開始時の割合: 0〜1のfloat)
// - AbilityDataAsset.ChargeRequired は int の public フィールド(0=チャージ無し。D-260)
public class ExChargeTestFixture
{
    public readonly List<Object> Created = new();
    public readonly AbilityMotionState MotionState;
    public readonly ExChargeSettingsDataAsset Settings;
    public readonly ExChargeManager Manager;

    // motionStateを渡すと、それを購読する(AbilityUseTestFixtureなど、別の戦闘一式と同じAbilityMotionStateを使うため)
    public ExChargeTestFixture(
        AbilityMotionState motionState = null,
        int actionCharge = 20,
        int damageChargePerHpPercent = 1,
        int maxDamageCharge = 30,
        int minDamageHpPercent = 5,
        float initialChargeRatio = 0.5f)
    {
        MotionState = motionState ?? new AbilityMotionState();
        Settings = ScriptableObject.CreateInstance<ExChargeSettingsDataAsset>();
        Settings.ActionCharge = actionCharge;
        Settings.DamageChargePerHpPercent = damageChargePerHpPercent;
        Settings.MaxDamageCharge = maxDamageCharge;
        Settings.MinDamageHpPercent = minDamageHpPercent;
        Settings.InitialChargeRatio = initialChargeRatio;
        Created.Add(Settings);
        Manager = new ExChargeManager(Settings, MotionState);
    }

    // 後始末。生成したScriptableObjectをすべて破棄する
    public void Dispose()
    {
        foreach (var obj in Created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        Created.Clear();
    }

    // チャージの必要量を指定したアビリティ。0ならチャージの要らない(EX以外の)アビリティ
    public AbilityDataAsset CreateAbility(string name, int chargeRequired = 0)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = name;
        ability.ChargeRequired = chargeRequired;
        ability.Target = AbilityTarget.Single;
        ability.AttackCount = 1;
        Created.Add(ability);
        return ability;
    }

    // 指定した最大HPで、指定したアビリティを持つ生存キャラ(HPは最大)
    public CharacterStatus CreateCharacter(string id, int maxHp = 100, CharacterTeam team = CharacterTeam.Player, params AbilityDataAsset[] abilities)
    {
        var character = new CharacterStatus(id, id, null, team, 10f, 100f, 0f, maxHp);
        character.Abilities = abilities.ToList();
        return character;
    }

    public int? Charge(CharacterStatus character, AbilityDataAsset ability) => Manager.GetCharge(character.Id, ability);

    // targetが1つの技で、hitDamagesのヒットを順に受ける(モーションの要求→各ヒット→再生終了まで流す)
    public void ReceiveDamage(CharacterStatus target, params int[] hitDamages)
    {
        var hits = hitDamages
            .Select(d => new AbilityHit(new List<AbilityHitTargetDamage> { new AbilityHitTargetDamage(target, d) }))
            .ToArray();
        PlayMotion("attacker", hits);
    }

    // 任意のヒット内訳で1つのモーションを要求し、全ヒットを反映して再生終了まで流す
    public void PlayMotion(string actorId, params AbilityHit[] hits)
    {
        MotionState.RequestMotion(new AbilityMotionRequest(actorId, "技", "Attack", hits, AttributeType.None, AttackType.Melee));
        foreach (var _ in hits)
        {
            MotionState.NotifyHit();
        }
        MotionState.NotifyMotionFinished();
    }

    // actorがEX以外のabilityをtimes回使ったことを通知する(行動のチャージを溜める)
    public void UseTimes(CharacterStatus actor, AbilityDataAsset ability, int times)
    {
        for (var i = 0; i < times; i++)
        {
            Manager.NotifyAbilityUsed(actor, ability);
        }
    }
}
