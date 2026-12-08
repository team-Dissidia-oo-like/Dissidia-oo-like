using System;
using System.Collections.Generic;
using System.Linq;

// アビリティ+使用者+対象候補一覧を受け取り、対象解決→ヒットごとのダメージ算出→
// バフ・デバフ付与→ApplyAdditionalEffect呼び出し→AbilityMotionState.RequestMotion呼び出しまでを行う実行エンジン。
// ダメージのHP反映はここでは行わず、AbilityMotionState側で各ヒットのタイミング(NotifyHit)まで遅延させる
// (ダメージ表示とHPバーの減少を同じタイミングにするため)。バフ・デバフ付与はこの時点で即座に実行する。
// 追加効果(ApplyAdditionalEffect)はここでは発動せず、モーション要求に入れて渡し、モーションの決まった瞬間
// (AbilityMotionState.NotifyAdditionalEffect、無ければ再生終了時)に1回だけ発動させる(D-168・D-169)。
// Single/SingleAllyの対象はselectedTargetで受け取る。未指定(null)の場合は
// 選択UI/AIが無い手番(現状は敵)向けに、暫定的に対象候補の先頭(0番目)を選ぶ。
// abilityUseManagerを渡されたときは、使用回数を1減らし(D-205)、使用者が次の1回を強めるバフ(大地の魔力)を持てば免除して解除する(D-209)。
// 渡されない(null)呼び出しは回数も数えず、バフの免除も倍率も解除も働かない。
// 倍率(NextAbilityBuffDataAsset.DamageMultiplier)は1発ごとのダメージに掛け、回復量には掛けない(D-208)。
// 相手チームへの単体攻撃の対象がかばわれていれば、対象解決の直後に対象そのものをかばうキャラへすり替え、
// 以降のダメージ・デバフ・追加効果・狙う相手をすべてすり替え後の対象で決める(D-188)。かばう組はモーション要求に載せる(D-189)。
// クリティカルは、技を選んだ時点でヒット→対象の順に全部判定する(D-212・D-214)。randomがnullなら判定しない。
// 使用者が絶対の大魔導士(TrapTriggerBuffDataAsset)を持つときは、バフ・デバフの付与より前に、攻撃した相手に付いているトラップを
// 誘発の予約(TrapTrigger)として戻り値のTrapTriggersに入れる。発動はせず、BattleLoopが攻撃の演出の後に、反撃より先に再生する(ticket-324)。
// 撃ち終わった後にもう一度発動するか(HasFollowUp)も、すり替わり先について付与より前に決めて戻り値に入れる(D-257)。
// isFollowUpは、BattleLoopが追撃の2回目として呼ぶとき。行動負荷の戻し・使用回数の消費・大地の魔力・予約・追撃の判定を通さない(D-258)。
// かばう・クリティカル・弱点・バフ/デバフの付与・追加効果は通常どおり2回目の時点で決まる
public static class AbilityExecutor
{
    // 追加効果の確率判定に使う乱数。Executeのrandomが省略(null)のときだけ、全アビリティで共有するこの本番用を使う。
    // randomそのものはnullのままにする(クリティカルは、randomがnullなら判定しないため)
    static readonly IRandomSource DefaultRandom = new SystemRandomSource();

    public static AbilityReservations Execute(
        AbilityDataAsset ability,
        CharacterStatus user,
        IReadOnlyList<CharacterStatus> characters,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager,
        TurnOrderCalculator turnOrderCalculator,
        AbilityMotionState abilityMotionState,
        CharacterStatus selectedTarget = null,
        IRandomSource random = null,
        AbilityUseManager abilityUseManager = null,
        bool isFollowUp = false)
    {
        var context = new AbilityContext(user, characters, statusEffectManager, specialParameterManager, abilityUseManager);
        // 加護などで別のアビリティにすり替わる場合(BuffVariantAbilityDataAsset)、以降はすべてすり替わり先で決める
        ability = ability.ResolveVariant(context);
        // 追撃するかは、下のTriggeredBuffs付与より前に決める(技が自分で付けるバフで、その技自身は追撃しない)。追撃からは追撃しない(D-257)
        var hasFollowUp = !isFollowUp && ability.HasFollowUp(context);
        // 行動負荷が軽ければ、使った時点で使用者のゲージを戻して次の手番を早める(ターンアイコンの先読みは手番の終わりに更新される)。
        // 追撃の2回目は同じ1回の行動なので戻さない(D-258)
        if (!isFollowUp)
        {
            if (turnOrderCalculator != null) turnOrderCalculator.ApplyGaugeRefund(user, ability.ActionLoad);
            else user.NextTurnCount += TurnOrderCalculator.GaugeRefund(ability.ActionLoad);
        }
        var targets = ResolveTargets(ability.Target, user, characters, selectedTarget);
        var cover = ResolveCover(ability.Target, user, targets, statusEffectManager);
        if (cover != null)
        {
            targets = new List<CharacterStatus> { cover.Coverer };
        }
        // 攻撃回数・再生するstate名・表示名は、下のTriggeredBuffs付与より前に続けて決める。
        // contextは状態のコピーではなくStatusEffectManagerの中身をそのまま見ているため、付与の後に決めると
        // 「攻撃回数は付与前、stateは付与後」と食い違い、クリップのOnHitの数とヒット数が合わなくなる
        var attackCount = ability.CalculateAttackCount(context);
        var motionStateName = ability.ResolveMotionStateName(context);
        var powerPerHit = ability.CalculatePower(context);
        // 発動時の名前ポップアップに出す名前。内容が変化していれば変化後の表示名(例: 疾風斬り+)
        var enhancedName = ability.ResolveEnhancedName(context);
        var abilityName = string.IsNullOrEmpty(enhancedName) ? ability.Name : enhancedName;
        // 使用回数の消費と大地の魔力の確認・解除は、下のTriggeredBuffs付与より前に行う。
        // 後だと、アースクエイクが自分で付ける大地の魔力をその場で解除してしまう。追撃の2回目では消費も確認もしない(D-258)
        var damageMultiplier = 1f;
        if (abilityUseManager != null && !isFollowUp)
        {
            var nextBuff = statusEffectManager.GetActiveEffects(user.Id).FirstOrDefault(e => e.Asset is NextAbilityBuffDataAsset);
            var skipUseCost = false;
            if (nextBuff != null)
            {
                var asset = (NextAbilityBuffDataAsset)nextBuff.Asset;
                damageMultiplier = asset.DamageMultiplier;
                skipUseCost = asset.SkipUseCost;
                statusEffectManager.Remove(user.Id, nextBuff);
            }
            if (!skipUseCost) abilityUseManager.Consume(user.Id, ability);
        }
        // 1発ごとに相手を選び直す技(RandomOpponent)は、誰に当たるかがヒットの内訳を作るまで決まらないので、予約はその後に取る
        var isRandomOpponent = ability.Target == AbilityTarget.RandomOpponent;
        // 反撃の予約は、下のTriggeredBuffs/TriggeredDebuffsの付与より前に取る(D-227)。誰が反撃するかは技を選んだ時点で決まる
        var counters = isRandomOpponent ? AbilityReservations.Empty : ReserveCounters(user, targets, attackCount, statusEffectManager);
        // 誘発の予約も付与前に取る。後だと、この技が付ける絶対の大魔導士やトラップまで予約に入り、メテオを撃った直後に自分で付けたコメットが爆発してしまう
        IReadOnlyList<TrapTrigger> trapTriggers = isRandomOpponent ? Array.Empty<TrapTrigger>() : ReserveTrapTriggers(user, targets, attackCount, statusEffectManager);

        // TriggeredBuffs/TriggeredDebuffsはCreateAssetMenuで新規作成した直後や
        // ScriptableObject.CreateInstance直後は未設定(null)のことがあるため、
        // 空配列として扱う
        // 付き先はアビリティのデータで決める(D-191)。付けたキャラ(Source)はどの付き先でも使った本人
        var buffRecipients = ResolveBuffRecipients(ability.TriggeredBuffRecipient, user, characters);
        foreach (var buff in ability.TriggeredBuffs ?? Array.Empty<BuffDataAsset>())
        {
            foreach (var recipient in buffRecipients)
            {
                statusEffectManager.TryApply(recipient.Id, buff, user);
            }
        }

        // デバフはヒットの計算より前に付け、その技自身のヒットから効かせる(D-267)。アイコンもこの時点で出るため、見え方と効き方をそろえる
        if (!isRandomOpponent) ApplyTriggeredDebuffs(ability, user, targets, statusEffectManager);

        // 使用者の攻撃力の倍率(加速)は、上のTriggeredBuffs付与の後に読む(薙ぎ払いが自分で付ける加速をその技から効かせる)
        var attackMultiplier = context.GetAttackMultiplier(user.Id);
        var hits = CreateHits(ability, powerPerHit, attackCount, user, targets, statusEffectManager, random, damageMultiplier,
            randomCandidates: isRandomOpponent ? targets : null, pickRandom: random ?? DefaultRandom, attackMultiplier: attackMultiplier);
        if (isRandomOpponent)
        {
            // 以降のデバフ付与・追加効果・狙う相手・予約は、実際に当たった相手(重複なし、1発目に選んだ相手が先頭)で決める(D-201)
            targets = hits.SelectMany(hit => hit.TargetDamages.Select(damage => damage.Target)).Distinct().ToList();
            counters = ReserveCounters(user, targets, attackCount, statusEffectManager);
            trapTriggers = ReserveTrapTriggers(user, targets, attackCount, statusEffectManager);
        }

        // RandomOpponentは当たった相手が分かってから付けるので、その技自身のヒットには効かない(D-267)
        if (isRandomOpponent) ApplyTriggeredDebuffs(ability, user, targets, statusEffectManager);

        var targetIds = targets.Select(t => t.Id).ToList();
        // 追加効果を持たない(基底のまま上書きしていない)アビリティでは要求に何も入れない。
        // 入れておくと、クリップのイベントの置き間違い(追加効果の無い技にOnApplyAdditionalEffect)に警告が出なくなる
        Action additionalEffect = HasAdditionalEffect(ability)
            ? () => ability.ApplyAdditionalEffect(user.Id, targetIds, statusEffectManager, turnOrderCalculator, characters, random ?? DefaultRandom)
            : null;

        // 狙う相手は、全体攻撃でもプレイヤーがカーソルで選んでいた相手を優先する(D-148)。選択の無い手番(敵)は対象の先頭。
        // かばったときはかばうキャラ(行為者はそのキャラの方へ向き直り、そのキャラの手前まで寄る)
        var focusTarget = cover != null ? cover.Coverer : selectedTarget ?? targets.FirstOrDefault();
        abilityMotionState.RequestMotion(new AbilityMotionRequest(user.Id, abilityName, motionStateName, hits, ability.Attribute, ability.AttackType, focusTarget,
            additionalEffect: additionalEffect, cover: cover,
            // 追撃するときは1回目の合計ダメージを出さず、2回目で両方を足した合計を出す
            holdsTotalDamage: hasFollowUp, continuesTotalDamage: isFollowUp));
        // 追撃の2回目では予約を取り直さない。反撃・誘発は1回目の予約だけを、2回目の後に再生する(D-258)
        if (isFollowUp) return AbilityReservations.Empty;
        return new AbilityReservations(counters.Counters, trapTriggers, hasFollowUp);
    }

    // 対象それぞれに、技のTriggeredDebuffsを付ける
    static void ApplyTriggeredDebuffs(AbilityDataAsset ability, CharacterStatus user, IReadOnlyList<CharacterStatus> targets, StatusEffectManager statusEffectManager)
    {
        foreach (var target in targets)
        {
            foreach (var debuff in ability.TriggeredDebuffs ?? Array.Empty<DebuffDataAsset>())
            {
                statusEffectManager.TryApply(target.Id, debuff, user); // 付与したキャラ(使用者)を覚えさせる。トラップの威力計算に使う(D-160)
            }
        }
    }

    // 使用者が絶対の大魔導士を持っているとき、相手陣営の対象に付いているトラップを、対象の並び順→付いた順(AppliedOrder)で予約する。
    // 攻撃回数が0の技(攻撃しない技)や味方への技、使用者が持っていないときは空。ヒット数ぶんには増やさず、対象×トラップごとに1件。
    // 予約は付与前のActiveStatusEffectを指すので、この技が同名のトラップを付け直して入れ替わっても発動できる
    static IReadOnlyList<TrapTrigger> ReserveTrapTriggers(CharacterStatus user, IReadOnlyList<CharacterStatus> targets, int attackCount, StatusEffectManager statusEffectManager)
    {
        var triggers = new List<TrapTrigger>();
        if (attackCount < 1 || statusEffectManager == null) return triggers;
        if (!statusEffectManager.GetActiveEffects(user.Id).Any(e => e.Asset is TrapTriggerBuffDataAsset)) return triggers;

        foreach (var target in targets.Where(t => t.Team != user.Team))
        {
            var traps = statusEffectManager.GetActiveEffects(target.Id)
                .Where(e => e.Asset is TrapDebuffDataAsset)
                .OrderBy(e => e.AppliedOrder);
            foreach (var trap in traps)
            {
                triggers.Add(new TrapTrigger(target, trap));
            }
        }
        return triggers;
    }

    // 反撃の実行(D-230)。反撃のアビリティを、攻撃者を対象にした1回の攻撃としてモーション要求にする。
    // ダメージの式(耐性・軽減)・HPへの反映・ダメージ表示・HPストッパーの評価は、Executeと同じ経路(CreateHits・AbilityMotionState)を通る。
    // すり替わり・かばう・予約(反撃への反撃)・自身のバフ/デバフの付与・追加効果は通さない。反撃の予約は返さないので、反撃は反撃を呼ばない(D-231)。
    // turnOrderCalculatorはExecuteと引数をそろえるためのもので、今は使わない(追加効果を通さないため)
    public static void ExecuteCounter(
        AbilityDataAsset counterAbility,
        CharacterStatus counterer,
        CharacterStatus attacker,
        IReadOnlyList<CharacterStatus> characters,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager,
        TurnOrderCalculator turnOrderCalculator,
        AbilityMotionState abilityMotionState,
        IRandomSource random = null)
    {
        var context = new AbilityContext(counterer, characters, statusEffectManager, specialParameterManager);
        var attackCount = counterAbility.CalculateAttackCount(context);
        var motionStateName = counterAbility.ResolveMotionStateName(context);
        var powerPerHit = counterAbility.CalculatePower(context);
        var hits = CreateHits(counterAbility, powerPerHit, attackCount, counterer, new List<CharacterStatus> { attacker }, statusEffectManager, random, // 反撃にもクリティカルが乗る(D-230)。大地の魔力の倍率は掛けない
            attackMultiplier: context.GetAttackMultiplier(counterer.Id));
        abilityMotionState.RequestMotion(new AbilityMotionRequest(counterer.Id, counterAbility.Name, motionStateName, hits, counterAbility.Attribute, counterAbility.AttackType, attacker));
    }

    // ヒットごとに、どの対象へいくつダメージを与えるかを算出する。
    // 威力計算は将来的に乱数が入り毎回変動しうるため、ヒットごとにCalculateDamagePerHitを都度呼び出し、
    // その結果をHP反映(NotifyHit時)・表示の両方で使い回すことでズレが起きないようにする
    // 対象の被ダメージ軽減(D-196)も同じ式で掛ける。1ヒットで解除される軽減(気合)は、対象の最初のヒットだけに使い、
    // 外すのはHP反映(NotifyHit)の時点。使う軽減は usedReductions で数え、2ヒット目以降に掛けない
    // ExecuteCounterも同じ計算を通す(D-230)
    // damageMultiplier: 大地の魔力のような、守備・耐性・軽減を掛けた後のダメージに掛ける倍率(D-208)。回復量には掛けない
    // 使用者の与ダメージ倍率(D-244)も、技を選んだこの時点で読んでダメージに掛ける。回復量には掛けない
    static List<AbilityHit> CreateHits(AbilityDataAsset ability, float powerPerHit, int attackCount, CharacterStatus user, IReadOnlyList<CharacterStatus> targets, StatusEffectManager statusEffectManager, IRandomSource random = null, float damageMultiplier = 1f,
        IReadOnlyList<CharacterStatus> randomCandidates = null, IRandomSource pickRandom = null, float attackMultiplier = 1f)
    {
        // 1発ごとに相手を選び直す技(RandomOpponent)用。候補ごとの残りHPを発動時のダメージで積算して見積もり(実際のHPは見ない。D-202)、
        // 0以下になった相手を以降の発の候補から外す
        var remainingHp = randomCandidates?.ToDictionary(candidate => candidate, candidate => candidate.CurrentHp.CurrentValue);
        var usedReductions = new HashSet<ActiveStatusEffect>();
        var dealtMultiplier = statusEffectManager?.GetDamageDealtMultiplier(user.Id) ?? 1f;
        var hits = new List<AbilityHit>();
        for (var hitIndex = 0; hitIndex < attackCount; hitIndex++)
        {
            var targetDamages = new List<AbilityHitTargetDamage>();
            // 使用者の効果による、何発目かで変わる倍率(アドレナリン)。回復量には掛けない
            var hitMultiplier = statusEffectManager?.GetHitDamageMultiplier(user.Id, hitIndex) ?? 1f;
            var hitTargets = targets;
            if (remainingHp != null)
            {
                var alive = randomCandidates.Where(candidate => remainingHp[candidate] > 0).ToList();
                hitTargets = alive.Count == 0 ? new List<CharacterStatus>() : new List<CharacterStatus> { alive[pickRandom.Next(alive.Count)] };
            }
            foreach (var target in hitTargets)
            {
                var isHeal = ability.EffectType == AbilityEffectType.Heal;
                if (isHeal)
                {
                    targetDamages.Add(new AbilityHitTargetDamage(target, CalculateRoundedHealPerHit(powerPerHit, user), isHeal: true));
                    continue;
                }
                // 固定ダメージの技は、対象の被ダメージを減らす効果を掛けず使いもしない。クリティカルの判定もしない(乱数も引かない)
                var isFixed = ability.IsFixedDamage;
                var taken = statusEffectManager.ResolveDamageTaken(target.Id, usedReductions, ignoreReductions: isFixed);
                var isCritical = !isFixed && CriticalRule.Roll(statusEffectManager.GetCriticalRate(user.Id, target.Id), random);
                var hitDamage = CalculateRoundedDamagePerHit(powerPerHit, user, target, ability.AttackType, ability.Attribute, taken.Multiplier * dealtMultiplier * damageMultiplier * hitMultiplier, isCritical, attackMultiplier, isFixed);
                if (remainingHp != null) remainingHp[target] -= hitDamage;
                // 弱点の印は、ダメージ計算と同じ時点の耐性で決める(D-225)。相手チームの対象だけで、味方への技は数えない。
                // 固定ダメージの技は耐性を見ないので付けない
                var isWeakness = !isFixed && target.Team != user.Team && target.IsWeakTo(ability.Attribute);
                targetDamages.Add(new AbilityHitTargetDamage(target, hitDamage, onLanded: CreateConsumeAction(statusEffectManager, target, taken), isCritical: isCritical, isWeakness: isWeakness));
            }
            hits.Add(new AbilityHit(targetDamages));
        }
        return hits;
    }

    // 相手チームへの攻撃回数1以上の技で、かばった後の対象のうち反撃の効果を持つ者を、対象の並び順に予約する(D-228)。
    // ダメージ量・ヒット数は問わず、持ち主ごとに1件。味方への技・攻撃回数0の技は空
    static AbilityReservations ReserveCounters(CharacterStatus user, IReadOnlyList<CharacterStatus> targets, int attackCount, StatusEffectManager statusEffectManager)
    {
        if (attackCount < 1 || statusEffectManager == null) return AbilityReservations.Empty;

        var counters = new List<CounterReservation>();
        foreach (var target in targets.Where(t => t.Team != user.Team))
        {
            var counterAbility = statusEffectManager.FindCounterAbility(target.Id);
            if (counterAbility != null)
            {
                counters.Add(new CounterReservation(target, user, counterAbility));
            }
        }
        return new AbilityReservations(counters);
    }

    // 追加効果を持つか = ApplyAdditionalEffectを上書きしているか。型ごとに1回だけ調べて覚える。
    // 派生に「持つ」フラグを別に立てさせる形にしないのは、立て忘れると上書きした追加効果が黙って発動しなくなるため
    // (こちらの判定は、上書きしたのに中身が空の派生を「持つ」と扱うだけで、効果が消えることは無い)。
    // 引数の型まで指定して引くので、将来ApplyAdditionalEffectにオーバーロードが増えても曖昧にならない
    static readonly Dictionary<Type, bool> HasAdditionalEffectCache = new();
    static readonly Type[] ApplyAdditionalEffectParameters =
        { typeof(string), typeof(IReadOnlyList<string>), typeof(StatusEffectManager), typeof(TurnOrderCalculator), typeof(IReadOnlyList<CharacterStatus>), typeof(IRandomSource) };

    static bool HasAdditionalEffect(AbilityDataAsset ability)
    {
        var type = ability.GetType();
        if (!HasAdditionalEffectCache.TryGetValue(type, out var has))
        {
            var method = type.GetMethod(nameof(AbilityDataAsset.ApplyAdditionalEffect), ApplyAdditionalEffectParameters);
            has = method != null && method.DeclaringType != typeof(AbilityDataAsset);
            HasAdditionalEffectCache[type] = has;
        }
        return has;
    }

    // 実際に撃ったときの1発のダメージを、HPを変えずに求める。敵AIの「倒せる」判定が使う(D-155)。
    // 実行時(Execute)と同じ式・同じ丸めを通すので、予測と実際がずれない
    // 対象が今持っている被ダメージ軽減のうち、1ヒットで解除されるもの(気合)は含めない(最初の1ヒットだけに掛かるため。PredictTotalDamageが数える)
    // 使用者の与ダメージ倍率も掛ける(D-245)
    // その技が付けるデバフは、付けた後の対象の写しで計算する(実際にもその技自身のヒットから効くため。D-267・D-269)
    public static int PredictDamagePerHit(AbilityDataAsset ability, CharacterStatus user, CharacterStatus target, IAbilityContext context) =>
        PredictHit(ability, ability.CalculatePower(context), user, context.PredictTarget(ability, target, includeOneHit: false), context);

    // 予測の1発。対象と被ダメージの倍率は、PredictTargetで得たデバフ後のもの
    static int PredictHit(AbilityDataAsset ability, float power, CharacterStatus user, PredictedTarget predicted, IAbilityContext context) =>
        CalculateRoundedDamagePerHit(power, user, predicted.Target, ability.AttackType, ability.Attribute,
            predicted.DamageTakenMultiplier * context.GetDamageDealtMultiplier(user.Id), attackMultiplier: context.GetAttackMultiplier(user.Id),
            isFixedDamage: ability.IsFixedDamage);

    // 全ヒットの合計の予測。1ヒットで解除される軽減(気合)は最初の1ヒットだけに掛ける。敵AIの「倒せる」判定が使う(D-196)。
    // 予測のために軽減の効果は使わない(外さない)
    public static int PredictTotalDamage(AbilityDataAsset ability, CharacterStatus user, CharacterStatus target, IAbilityContext context)
    {
        var attackCount = ability.CalculateAttackCount(context);
        if (attackCount <= 0) return 0;

        var power = ability.CalculatePower(context);
        var firstHit = PredictHit(ability, power, user, context.PredictTarget(ability, target, includeOneHit: true), context);
        return firstHit + PredictHit(ability, power, user, context.PredictTarget(ability, target, includeOneHit: false), context) * (attackCount - 1);
    }

    static int CalculateRoundedDamagePerHit(float power, CharacterStatus user, CharacterStatus target, AttackType attackType, AttributeType attribute, float damageTakenMultiplier = 1f, bool isCritical = false, float attackMultiplier = 1f, bool isFixedDamage = false) =>
        ToWholeAmount(CalculateDamagePerHit(power, user, target, attackType, attribute, damageTakenMultiplier, isCritical, attackMultiplier, isFixedDamage));

    // floatの掛け算の誤差で、ちょうどの値(50など)が49.99999になっても切り捨てで1減らないよう、切り捨ての前に足す値
    const float FloorTolerance = 1e-4f;

    // ダメージ・回復量を整数にする。端数は切り捨てる(トラップも同じ)
    internal static int ToWholeAmount(float amount) => (int)Math.Floor(amount + FloorTolerance);

    // そのヒットで使う、1ヒットで解除される軽減を外す処理。使う軽減が無ければnull
    internal static Action CreateConsumeAction(StatusEffectManager statusEffectManager, CharacterStatus target, DamageTaken taken)
    {
        if (taken.Consumed.Count == 0) return null;

        return () =>
        {
            foreach (var effect in taken.Consumed)
            {
                statusEffectManager.Remove(target.Id, effect);
            }
        };
    }

    // Powerは「技の持ち主が素のAttackで、DefenseがBenchmarkDefenseの相手に1発当てたときのダメージ」(回復技は回復量)。
    // 実際の値は、使用者のAttackが素の値から増減した割合と、対象のDefenseが基準から離れた分だけ増減する
    const float BenchmarkDefense = 100f;
    // 防御の効き方を決める上限。Defenseがこの値に近づくほどダメージが0に近づく(FF系の (256 - 防御) / 256 にならった形)
    const float DefenseCap = 256f;

    // 使用者のAttackが素の値の何倍か。素のAttackが0以下なら比を取れないので1倍とする
    static float AttackRatio(CharacterStatus user) =>
        user.BaseAttack > 0f ? user.Attack / user.BaseAttack : 1f;

    // 1発あたりの回復量 = max(0, Power × 使用者Attack / 使用者の素のAttack)。対象の防御・属性耐性・攻撃属性耐性は見ない。
    // 最大HPでの頭打ちはHPへ反映するとき(CharacterStatus.ApplyHeal)に行い、ここでは掛けない(表示は計算値のまま)
    static int CalculateRoundedHealPerHit(float power, CharacterStatus user) =>
        ToWholeAmount(Math.Max(0f, power * AttackRatio(user)));

    // 1発あたりのダメージ = max(0, Power × (使用者Attack / 使用者の素のAttack) × 加速の倍率 × (DefenseCap - 対象Defense) / (DefenseCap - BenchmarkDefense)
    //                          × (1 - 属性耐性) × (1 - 攻撃属性耐性) × 対象の被ダメージ軽減の倍率) × クリティカル倍率(出たとき1.5。D-213)
    // damageTakenMultiplierには、呼び出し側が使用者の与ダメージ倍率(D-244)も掛けて渡す
    // トラップ(TrapExecutor)も同じ式を使う(D-160)。乱数は引かず、クリティカルかは判定済みの値を受け取る(予測・トラップは常にfalse。D-214)
    // attackMultiplierは使用者の攻撃力に掛ける倍率(加速)。トラップは掛けない(既定の1)
    // isFixedDamage(固定ダメージの技)なら、対象の防御・属性耐性・攻撃タイプ耐性を見ない(倍率1)。
    // 被ダメージを減らす効果を外すのは呼び出し側(damageTakenMultiplierを求めるとき)
    internal static float CalculateDamagePerHit(float power, CharacterStatus user, CharacterStatus target, AttackType attackType, AttributeType attribute, float damageTakenMultiplier = 1f, bool isCritical = false, float attackMultiplier = 1f, bool isFixedDamage = false)
    {
        // Defenseが上限を超えても負にしない(Attackが負のときに掛け合わせて正のダメージに戻らないように)
        var defenseMultiplier = isFixedDamage ? 1f : Math.Max(0f, (DefenseCap - target.Defense) / (DefenseCap - BenchmarkDefense));
        var rawDamage = power * AttackRatio(user) * attackMultiplier * defenseMultiplier;
        var attributeMultiplier = isFixedDamage ? 1f : 1f - target.GetAttributeResistance(attribute);
        var attackTypeMultiplier = isFixedDamage ? 1f : 1f - target.GetAttackTypeResistance(attackType);
        var criticalMultiplier = isCritical ? CriticalRule.Multiplier : 1f;
        return Math.Max(0f, rawDamage * attributeMultiplier * attackTypeMultiplier * damageTakenMultiplier * criticalMultiplier);
    }

    static List<CharacterStatus> ResolveTargets(
        AbilityTarget target, CharacterStatus user, IReadOnlyList<CharacterStatus> characters, CharacterStatus selectedTarget)
    {
        switch (target)
        {
            case AbilityTarget.All:
            case AbilityTarget.RandomOpponent: // RandomOpponentは、1発ごとに選ぶ候補(生きている相手全員)。実際に当たる相手は、ヒットの内訳を作る時点で決まる
                return characters.Where(c => c.Team != user.Team && c.IsAlive).ToList();
            case AbilityTarget.AllAlly:
                return characters.Where(c => c.Team == user.Team && c.IsAlive).ToList();
            case AbilityTarget.SingleAlly:
                return ToSingleList(selectedTarget ?? characters.FirstOrDefault(c => c.Team == user.Team && c.IsAlive));
            default:
                // Single: 選択結果が無ければ暫定的に敵側の生存者の先頭を対象にする
                return ToSingleList(selectedTarget ?? characters.FirstOrDefault(c => c.Team != user.Team && c.IsAlive));
        }
    }

    // 相手チームへの単体攻撃で、対象をかばうキャラがいれば、かばう組を返す。かばわないならnull(D-188)。
    // 全体攻撃・味方への技はかばわない。かばうキャラの条件(生きている・本人でない・同じチーム)はFindCovererが見る
    static AbilityCover ResolveCover(AbilityTarget target, CharacterStatus user, List<CharacterStatus> targets, StatusEffectManager statusEffectManager)
    {
        if (target != AbilityTarget.Single || targets.Count != 1 || statusEffectManager == null) return null;

        var covered = targets[0];
        if (covered.Team == user.Team) return null;

        var coverer = statusEffectManager.FindCoverer(covered.Id);
        return coverer == null ? null : new AbilityCover(coverer, covered);
    }

    // TriggeredBuffsの付き先(D-191)
    static IReadOnlyList<CharacterStatus> ResolveBuffRecipients(BuffRecipient recipient, CharacterStatus user, IReadOnlyList<CharacterStatus> characters) =>
        recipient switch
        {
            BuffRecipient.AlliesExceptSelf => characters.Where(c => c.Team == user.Team && c != user && c.IsAlive).ToList(),
            BuffRecipient.AllAllies => characters.Where(c => c.Team == user.Team && c.IsAlive).ToList(),
            _ => new List<CharacterStatus> { user },
        };

    static List<CharacterStatus> ToSingleList(CharacterStatus character) =>
        character == null ? new List<CharacterStatus>() : new List<CharacterStatus> { character };
}