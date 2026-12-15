using System;
using System.Collections.Generic;
using System.Linq;
using R3;

// 枠の上書きアルゴリズム(1キャラ10枠、無/銀/金共通プール):
// 1. 同名の効果が既にあれば、枠を問わず常にそれを上書き
// 2. 空き枠があればそのまま追加
// 3. 満杯かつ既存に無枠があれば、その中で最も直近に付与された無枠を上書き
// 4. 満杯・無枠なし・新規が無枠または銀枠 -> 付与失敗
// 5. 満杯・無枠なし・新規が金枠 -> 直近付与されたものを上書き(それが金枠ならさらに1つ前を辿る。全部金枠なら失敗)
public class StatusEffectManager
{
    public const int MaxSlotCount = 10;

    public StatusEffectManager(TurnManager turnManager, BattleMemberManager battleMemberManager)
    {
        _turnManager = turnManager;
        turnManager.TurnEnded += HandleTurnEnded;
        _characters = battleMemberManager.Characters;

        // HPが0になった(戦闘不能になった)時点で、そのキャラに付いている効果をすべて解除する
        foreach (var character in _characters)
        {
            character.CurrentHp
                .Subscribe(hp =>
                {
                    if (hp <= 0) RemoveAll(character.Id);
                });
        }
    }

    // 敵AIの予測用(CreatePreview)。中身はCreatePreviewが入れる。手番の終わりを購読しないので持続ターンは減らず、EffectsChangedにも購読者がいない。
    // 引数を持たせない: VContainerは[Inject]の無い型ではprivateも含めて引数の最も多いコンストラクタを選ぶので、
    // 上の本来のコンストラクタより引数が多いと、DIがこちらを選んで解決に失敗する
    StatusEffectManager()
    {
    }

    readonly TurnManager _turnManager;
    readonly Dictionary<string, List<ActiveStatusEffect>> _activeEffectsByCharacterId = new();
    readonly Subject<string> _effectsChanged = new();
    IReadOnlyList<CharacterStatus> _characters; // CreatePreviewが写しの対象を入れるため、readonlyにしない
    int _appliedOrderCounter;

    // いずれかのキャラの効果一覧が変わるたびに、そのキャラIDを流す(中身は載せない。購読側がGetActiveEffectsで読み直す)。
    // 一覧が実際に変わらなかった操作(付与失敗・取り除く対象が無い等)では流れない。1回の操作で複数回流れることがある
    public Observable<string> EffectsChanged => _effectsChanged;

    // 対象キャラ自身の手番が終わるタイミングで持続ターンを1減らし、0以下になった効果を解除する。
    // この手番中に本人に付いた効果は減らさず、印を外すだけにする(D-264)
    void HandleTurnEnded(CharacterStatus actor)
    {
        if (!_activeEffectsByCharacterId.TryGetValue(actor.Id, out var list) || list.Count == 0)
        {
            return;
        }

        foreach (var effect in list.ToList())
        {
            if (effect.SkipsNextTurnEndDecrement)
            {
                effect.SkipsNextTurnEndDecrement = false;
                continue;
            }
            effect.RemainingTurns--;
            if (effect.RemainingTurns <= 0)
            {
                list.Remove(effect);
                effect.Asset.OnRemoved(actor, this);
            }
        }
        // 解除が起きなくても残りターンが減っているので、表示を更新させるために流す
        _effectsChanged.OnNext(actor.Id);
    }

    // source: 効果を付与したキャラ。トラップは発動時点のこのキャラの能力値でダメージを計算する(D-160)。付与元が無い経路ではnull
    public bool TryApply(string characterId, StatusEffectDataAsset effect, CharacterStatus source = null) =>
        TryApply(characterId, effect, source, null);

    // remainingTurns: 奪取で移すときに元の残りターンを引き継ぐ(D-171)。nullなら効果の持続ターンから数え始める
    bool TryApply(string characterId, StatusEffectDataAsset effect, CharacterStatus source, int? remainingTurns)
    {
        // 聖なる護りのように付与を断る効果が付いていれば、枠の判定より前に断る(D-199)。一覧は変えず、通知も流さない
        if (IsApplicationRefused(characterId, effect))
        {
            return false;
        }

        var target = ResolveCharacter(characterId);
        var list = GetOrCreateList(characterId);

        var sameName = list.FirstOrDefault(e => e.Name == effect.Name);
        if (sameName != null)
        {
            list.Remove(sameName);
            sameName.Asset.OnRemoved(target, this);
            list.Add(CreateActive(characterId, effect, source, remainingTurns));
            effect.OnApplied(target, this);
            _effectsChanged.OnNext(characterId);
            return true;
        }

        if (list.Count < MaxSlotCount)
        {
            list.Add(CreateActive(characterId, effect, source, remainingTurns));
            effect.OnApplied(target, this);
            _effectsChanged.OnNext(characterId);
            return true;
        }

        var mostRecentNoneFrame = list
            .Where(e => e.Frame == EffectFrame.None)
            .OrderByDescending(e => e.AppliedOrder)
            .FirstOrDefault();
        if (mostRecentNoneFrame != null)
        {
            list.Remove(mostRecentNoneFrame);
            mostRecentNoneFrame.Asset.OnRemoved(target, this);
            list.Add(CreateActive(characterId, effect, source, remainingTurns));
            effect.OnApplied(target, this);
            _effectsChanged.OnNext(characterId);
            return true;
        }

        if (effect.Frame != EffectFrame.Gold)
        {
            return false;
        }

        // 無枠が存在しない(=残りは銀・金枠のみ)ので、付与順が新しい順に走査し、
        // 最初に見つかった金枠以外(=銀枠)を上書き対象にする。直近が金枠なら1つ前を見る、を繰り返す形になる。
        // 該当が無ければ(=全て金枠)null のままとなり、下のnullチェックで付与失敗になる。
        var evictTarget = list
            .OrderByDescending(e => e.AppliedOrder)
            .FirstOrDefault(e => e.Frame != EffectFrame.Gold);
        if (evictTarget == null)
        {
            return false;
        }
        list.Remove(evictTarget);
        evictTarget.Asset.OnRemoved(target, this);
        list.Add(CreateActive(characterId, effect, source, remainingTurns));
        effect.OnApplied(target, this);
        _effectsChanged.OnNext(characterId);
        return true;
    }

    // characterIdに付いている効果をすべて、通常の解除と同じくOnRemovedを呼んで取り除く。何も付いていなければ何もしない
    void RemoveAll(string characterId)
    {
        if (!_activeEffectsByCharacterId.TryGetValue(characterId, out var list) || list.Count == 0) return;

        var removed = list.ToList();
        list.Clear();
        var character = ResolveCharacter(characterId);
        foreach (var effect in removed)
        {
            effect.Asset.OnRemoved(character, this);
        }
        _effectsChanged.OnNext(characterId);
    }

    public void Remove(string characterId, ActiveStatusEffect effect)
    {
        if (_activeEffectsByCharacterId.TryGetValue(characterId, out var list) && list.Remove(effect))
        {
            effect.Asset.OnRemoved(ResolveCharacter(characterId), this);
            _effectsChanged.OnNext(characterId);
        }
    }

    // characterIdが持つ、指定した効果アセットそのものを取り除く(例: 相互排他バフが競合相手を消す)。取り除けたらtrue。
    public bool TryRemoveEffect(string characterId, StatusEffectDataAsset effect)
    {
        var list = GetOrCreateList(characterId);
        var active = list.FirstOrDefault(e => e.Asset == effect);
        if (active == null)
        {
            return false;
        }
        list.Remove(active);
        effect.OnRemoved(ResolveCharacter(characterId), this);
        _effectsChanged.OnNext(characterId);
        return true;
    }

    // 対象が持つバフを任意に1つ取り除く(例: 2-ホワイトレーザーの「対象のバフを1つ消す」)。取り除けたらtrue。
    public bool TryRemoveOneBuff(string characterId)
    {
        var list = GetOrCreateList(characterId);
        var buff = list.FirstOrDefault(e => e.Asset is BuffDataAsset);
        if (buff == null)
        {
            return false;
        }
        list.Remove(buff);
        buff.Asset.OnRemoved(ResolveCharacter(characterId), this);
        _effectsChanged.OnNext(characterId);
        return true;
    }

    // fromCharacterIdが持つバフを任意に1つ奪い、toCharacterIdへ付与する(例: 1-スティールショット)。
    // 奪う側の枠状況にかかわらず対象からは取り除かれる(付与に失敗しても対象のバフは戻らない。D-109)。
    // 受け手への付与はTryApplyと同じ枠の規則を通り、残りターンと付与したキャラだけを元のまま引き継ぐ(D-171)。
    public bool TryTransferOneBuff(string fromCharacterId, string toCharacterId)
    {
        var fromList = GetOrCreateList(fromCharacterId);
        var buff = fromList.FirstOrDefault(e => e.Asset is BuffDataAsset);
        if (buff == null)
        {
            return false;
        }
        fromList.Remove(buff);
        buff.Asset.OnRemoved(ResolveCharacter(fromCharacterId), this);
        _effectsChanged.OnNext(fromCharacterId);
        // 受け手側の通知はTryApplyが付与に成功したときだけ流す(枠に入らなければ受け手の一覧は変わらない)
        TryApply(toCharacterId, buff.Asset, buff.Source, buff.RemainingTurns);
        return true;
    }

    // チーム間の入れ替え(例: EX-ミラージュスワップ。D-170)。enemyIdsのバフを全てallyIdsへ、allyIdsのデバフを全てenemyIdsへ移す。
    // 先に両方をまとめて取り除き(抜けたデバフの空きにバフが入れるように)、付与順の古いものから1つずつ、
    // 受け取る側でその時点の効果の数が一番少ない相手に移す(同数なら渡した並びが先の相手)。
    // 受け取る相手に同名があれば上書き(満杯でも入れる)。同名が無く満杯なら押し出さずに次の相手へ回し、誰にも入らなければ消える。
    // 戦闘不能のキャラはどちらの側にも入れない。どちらかの側に生きているキャラがいなければ何もしない(移し先が無いのに取り除かない)
    public void ExchangeTeamEffects(IReadOnlyList<string> allyIds, IReadOnlyList<string> enemyIds)
    {
        var allies = AliveIds(allyIds);
        var enemies = AliveIds(enemyIds);
        if (allies.Count == 0 || enemies.Count == 0)
        {
            return;
        }

        var buffs = TakeAll(enemies, e => e.Asset is BuffDataAsset);
        var debuffs = TakeAll(allies, e => e.Asset is DebuffDataAsset);
        Distribute(buffs, allies);
        Distribute(debuffs, enemies);
    }

    // 渡したIDのうち、戦闘不能でないキャラのID(並びはそのまま)。解決できないIDは生きている扱いで残す(D-107)
    List<string> AliveIds(IReadOnlyList<string> ids) =>
        (ids ?? Array.Empty<string>()).Where(id => ResolveCharacter(id)?.IsAlive != false).Distinct().ToList();

    // 各キャラから条件に合う効果を取り除き、付与順の古い順に並べて返す
    List<ActiveStatusEffect> TakeAll(IReadOnlyList<string> ids, Func<ActiveStatusEffect, bool> predicate)
    {
        var taken = new List<ActiveStatusEffect>();
        foreach (var id in ids)
        {
            var list = GetOrCreateList(id);
            var targets = list.Where(predicate).ToList();
            if (targets.Count == 0)
            {
                continue;
            }
            var character = ResolveCharacter(id);
            foreach (var effect in targets)
            {
                list.Remove(effect);
                effect.Asset.OnRemoved(character, this);
            }
            taken.AddRange(targets);
            _effectsChanged.OnNext(id);
        }
        return taken.OrderBy(e => e.AppliedOrder).ToList();
    }

    // characterIdが持つ効果のどれかが、incomingの付与を断るか(D-199)
    bool IsApplicationRefused(string characterId, StatusEffectDataAsset incoming) =>
        GetOrCreateList(characterId).Any(e => e.Asset.PreventsApplicationOf(incoming));

    // 効果を1つずつ、効果の数が一番少ない相手から順に試して移す。押し出しはしない(D-170)
    void Distribute(List<ActiveStatusEffect> effects, IReadOnlyList<string> recipientIds)
    {
        foreach (var effect in effects)
        {
            var candidates = recipientIds
                .Select((id, index) => (id, index, count: GetOrCreateList(id).Count))
                .OrderBy(c => c.count).ThenBy(c => c.index)
                .Select(c => c.id);
            foreach (var id in candidates)
            {
                if (IsApplicationRefused(id, effect.Asset))
                {
                    continue;
                }
                var list = GetOrCreateList(id);
                var sameName = list.FirstOrDefault(e => e.Name == effect.Name);
                if (sameName == null && list.Count >= MaxSlotCount)
                {
                    continue;
                }
                var character = ResolveCharacter(id);
                if (sameName != null)
                {
                    list.Remove(sameName);
                    sameName.Asset.OnRemoved(character, this);
                }
                list.Add(CreateActive(id, effect.Asset, effect.Source, effect.RemainingTurns)); // 残りターンと付与したキャラは元のまま(D-171)
                effect.Asset.OnApplied(character, this);
                _effectsChanged.OnNext(id);
                break;
            }
        }
    }

    // characterIdのキャラをかばうキャラ。いなければnull(D-186・D-187)。
    // かばう(Categoryが CoverのBuff)は守られる側に付き、付けたキャラ(Source)がかばう。
    // 付与順が一番新しいかばうだけを見て、その付けたキャラが生きていて・本人でなく・同じチームのときだけ返す
    // (一番新しいものがかばえないとき、古いかばうには戻らない)
    public CharacterStatus FindCoverer(string characterId)
    {
        var character = ResolveCharacter(characterId);
        if (character == null || !_activeEffectsByCharacterId.TryGetValue(characterId, out var list))
        {
            return null;
        }

        var cover = list
            .Where(e => e.Asset is BuffDataAsset buff && buff.Category == BuffCategory.Cover)
            .OrderByDescending(e => e.AppliedOrder)
            .FirstOrDefault();
        var source = cover?.Source;
        if (source == null || source == character || !source.IsAlive || source.Team != character.Team)
        {
            return null;
        }
        return source;
    }

    // characterIdが攻撃を受けたときに撃つ反撃のアビリティ(D-233)。反撃の効果が複数付いていれば付与順が一番新しいもの。無ければnull
    public AbilityDataAsset FindCounterAbility(string characterId)
    {
        if (!_activeEffectsByCharacterId.TryGetValue(characterId, out var list)) return null;

        return list
            .Where(e => e.Asset.CounterAbility != null)
            .OrderByDescending(e => e.AppliedOrder)
            .Select(e => e.Asset.CounterAbility)
            .FirstOrDefault();
    }

    // characterIdが今受けるダメージにかかる軽減の倍率(予測用。効果は使わない)。
    // includeOneHitがfalseなら、最初の1ヒットで解除される軽減(気合)を含めない。
    // ignoreReductionsがtrueなら、被ダメージを減らす効果(倍率1未満)を掛けず、増やす効果だけを掛ける(固定ダメージの技)
    public float GetDamageTakenMultiplier(string characterId, bool includeOneHit, bool ignoreReductions = false) =>
        GetOrCreateList(characterId)
            .Where(e => includeOneHit || !e.Asset.IsConsumedByHit)
            .Where(e => !ignoreReductions || !IsReduction(e))
            .Aggregate(1f, (multiplier, e) => multiplier * e.Asset.DamageTakenMultiplier);

    // 被ダメージを減らす効果か(倍率が1未満)。固定ダメージの技はこれを無視する
    static bool IsReduction(ActiveStatusEffect effect) => effect.Asset.DamageTakenMultiplier < 1f;

    // characterIdが今与えるダメージにかかる倍率(D-244)。持ち主の効果の倍率を掛け合わせる。効果は外さない
    public float GetDamageDealtMultiplier(string characterId) =>
        GetOrCreateList(characterId)
            .Aggregate(1f, (multiplier, e) => multiplier * e.Asset.DamageDealtMultiplier);

    // characterIdの攻撃力に掛ける倍率(加速)。持ち主の効果の倍率を掛け合わせる。
    // getSpecialParameterValueは持ち主の特殊パラメータの値を引く関数(このクラスは特殊パラメータを持たないため、呼び出し側が渡す)
    public float GetAttackMultiplier(string characterId, Func<SpecialParameterDataAsset, int> getSpecialParameterValue) =>
        GetOrCreateList(characterId)
            .Aggregate(1f, (multiplier, e) => multiplier * e.Asset.GetAttackMultiplier(getSpecialParameterValue));

    // characterIdが与える、技のhitIndex発目(0始まり)のダメージに掛ける倍率(アドレナリン)。持ち主の効果の倍率を掛け合わせる
    public float GetHitDamageMultiplier(string characterId, int hitIndex) =>
        GetOrCreateList(characterId)
            .Aggregate(1f, (multiplier, e) => multiplier * e.Asset.GetHitDamageMultiplier(hitIndex));

    // characterIdが、手番の終わりに次の行動順を上げる効果(加速)を持っているか
    public bool HastensOnOwnTurnEnd(string characterId) =>
        GetOrCreateList(characterId).Any(e => e.Asset.HastensOnOwnTurnEnd);

    // 実際に撃つ1ヒットぶんの、characterIdが受けるダメージの軽減(D-196)。
    // usedInBatchは、同じ計算(1回のExecute/CreateRequests)の中で、すでに「使う」と数えた1ヒットで解除される軽減。
    // それらは対象の最初のヒットで使い切るので、2ヒット目以降には掛けない。ここで使うものはusedInBatchへ足す。
    // 効果はここでは外さない。HPへ反映するとき(NotifyHit)に、戻り値のConsumedを外す。
    // ignoreReductionsがtrue(固定ダメージの技)なら、被ダメージを減らす効果は掛けず、使ったとも数えない(気合は後の攻撃のために残る)
    public DamageTaken ResolveDamageTaken(string characterId, ISet<ActiveStatusEffect> usedInBatch, bool ignoreReductions = false)
    {
        var multiplier = 1f;
        var consumed = new List<ActiveStatusEffect>();
        foreach (var effect in GetOrCreateList(characterId))
        {
            if (ignoreReductions && IsReduction(effect)) continue;
            if (effect.Asset.IsConsumedByHit)
            {
                if (!usedInBatch.Add(effect)) continue;
                consumed.Add(effect);
            }
            multiplier *= effect.Asset.DamageTakenMultiplier;
        }
        return new DamageTaken(multiplier, consumed);
    }

    // attackerIdがtargetIdを攻撃するときのクリティカル率(0〜1。D-215)。
    // 基本率に、攻撃者が持つCriticalRateBuffDataAssetの加算分を足す。OnlyWhenTargetHasNoBuffsの効果は、
    // 対象にバフ(BuffDataAsset)が1つも付いていないときだけ足す(デバフ・トラップは数えない。D-216)
    public float GetCriticalRate(string attackerId, string targetId)
    {
        var rate = CriticalRule.BaseRate;
        var targetHasBuff = false;
        var targetChecked = false;
        foreach (var effect in GetOrCreateList(attackerId))
        {
            if (effect.Asset is not CriticalRateBuffDataAsset criticalBuff) continue;

            if (criticalBuff.OnlyWhenTargetHasNoBuffs)
            {
                if (!targetChecked)
                {
                    targetHasBuff = GetOrCreateList(targetId).Any(e => e.Asset is BuffDataAsset);
                    targetChecked = true;
                }
                if (targetHasBuff) continue;
            }
            rate += criticalBuff.Rate;
        }
        return Math.Clamp(rate, 0f, 1f);
    }

    public IReadOnlyList<ActiveStatusEffect> GetActiveEffects(string characterId) => GetOrCreateList(characterId);

    // previewTarget(CharacterStatus.CreatePreviewCopyで作った写し。本物と同じId)に、本物と同じ効果一覧を持たせた予測用のインスタンスを返す(D-269)。
    // 写しへのTryApplyは、断る・同名の上書き・枠あふれ・相互排他の規則をそのまま通し、OnAppliedは写しの対象に効く。本物の一覧・対象は変えない。
    // 一覧の要素(ActiveStatusEffect)は本物と共有する。写しの側は一覧から外すだけで、要素の中身は書き換えない
    public StatusEffectManager CreatePreview(CharacterStatus previewTarget)
    {
        var preview = new StatusEffectManager
        {
            _characters = new[] { previewTarget },
            _appliedOrderCounter = _appliedOrderCounter,
        };
        preview._activeEffectsByCharacterId[previewTarget.Id] = new List<ActiveStatusEffect>(GetOrCreateList(previewTarget.Id));
        return preview;
    }

    // characterIdが三日月の兜のような、弱点を突くと追加ターンを得る効果を持っているか(D-226)。BattleLoopが技を実行した後に尋ねる(D-272)
    public bool HasExtraTurnOnWeakness(string characterId) =>
        GetActiveEffects(characterId).Any(e => e.Asset is ExtraTurnOnWeaknessBuffDataAsset);

    public ICharacterBuffState GetBuffState(string characterId) => new CharacterBuffState(GetOrCreateList(characterId));

    List<ActiveStatusEffect> GetOrCreateList(string characterId)
    {
        if (!_activeEffectsByCharacterId.TryGetValue(characterId, out var list))
        {
            list = new List<ActiveStatusEffect>();
            _activeEffectsByCharacterId[characterId] = list;
        }
        return list;
    }

    CharacterStatus ResolveCharacter(string characterId) => _characters.FirstOrDefault(c => c.Id == characterId);

    // characterId: 効果が付くキャラ。今の行動者なら、付与・奪取・入れ替えのどの経路でも減算を飛ばす印を付ける(D-264・D-265)
    ActiveStatusEffect CreateActive(string characterId, StatusEffectDataAsset effect, CharacterStatus source, int? remainingTurns = null)
    {
        var active = new ActiveStatusEffect(effect, _appliedOrderCounter++, source);
        if (remainingTurns.HasValue)
        {
            active.RemainingTurns = remainingTurns.Value;
        }
        // 予測用のインスタンス(CreatePreview)はTurnManagerを持たない。持続ターンも消化しないので、印は付けなくてよい
        var currentActor = _turnManager?.CurrentActor;
        active.SkipsNextTurnEndDecrement = currentActor != null && currentActor.Id == characterId;
        return active;
    }
}

// 1ヒットぶんの被ダメージ軽減。Multiplierはダメージに掛ける倍率、Consumedはそのヒットが当たったときに外す効果
public readonly struct DamageTaken
{
    public readonly float Multiplier;
    public readonly IReadOnlyList<ActiveStatusEffect> Consumed;

    public DamageTaken(float multiplier, IReadOnlyList<ActiveStatusEffect> consumed)
    {
        Multiplier = multiplier;
        Consumed = consumed;
    }
}
