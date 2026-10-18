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
        turnManager.TurnEnded += HandleTurnEnded;
        _characters = battleMemberManager.Characters;
    }

    readonly Dictionary<string, List<ActiveStatusEffect>> _activeEffectsByCharacterId = new();
    readonly Subject<string> _effectsChanged = new();
    readonly IReadOnlyList<CharacterStatus> _characters;
    int _appliedOrderCounter;

    // いずれかのキャラの効果一覧が変わるたびに、そのキャラIDを流す(中身は載せない。購読側がGetActiveEffectsで読み直す)。
    // 一覧が実際に変わらなかった操作(付与失敗・取り除く対象が無い等)では流れない。1回の操作で複数回流れることがある
    public Observable<string> EffectsChanged => _effectsChanged;

    // 対象キャラ自身の手番が終わるタイミングで持続ターンを1減らし、0以下になった効果を解除する
    void HandleTurnEnded(CharacterStatus actor)
    {
        if (!_activeEffectsByCharacterId.TryGetValue(actor.Id, out var list) || list.Count == 0)
        {
            return;
        }

        foreach (var effect in list.ToList())
        {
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
    public bool TryApply(string characterId, StatusEffectDataAsset effect, CharacterStatus source = null)
    {
        var target = ResolveCharacter(characterId);
        var list = GetOrCreateList(characterId);

        var sameName = list.FirstOrDefault(e => e.Name == effect.Name);
        if (sameName != null)
        {
            list.Remove(sameName);
            sameName.Asset.OnRemoved(target, this);
            list.Add(CreateActive(effect, source));
            effect.OnApplied(target, this);
            _effectsChanged.OnNext(characterId);
            return true;
        }

        if (list.Count < MaxSlotCount)
        {
            list.Add(CreateActive(effect, source));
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
            list.Add(CreateActive(effect, source));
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
        list.Add(CreateActive(effect, source));
        effect.OnApplied(target, this);
        _effectsChanged.OnNext(characterId);
        return true;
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
    // 奪う側の枠状況にかかわらず対象からは取り除かれる(付与に失敗しても対象のバフは戻らない)。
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
        TryApply(toCharacterId, buff.Asset, buff.Source); // 奪っても付与したキャラは元のまま
        return true;
    }

    // fromCharacterIdが持つバフを全てtoCharacterIdへ移す(例: EX-ミラージュスワップ)。移した数を返す。
    public int TransferAllBuffs(string fromCharacterId, string toCharacterId) =>
        TransferAll(fromCharacterId, toCharacterId, e => e.Asset is BuffDataAsset);

    // fromCharacterIdが持つデバフを全てtoCharacterIdへ移す(例: EX-ミラージュスワップ)。移した数を返す。
    public int TransferAllDebuffs(string fromCharacterId, string toCharacterId) =>
        TransferAll(fromCharacterId, toCharacterId, e => e.Asset is DebuffDataAsset);

    int TransferAll(string fromCharacterId, string toCharacterId, Func<ActiveStatusEffect, bool> predicate)
    {
        var fromList = GetOrCreateList(fromCharacterId);
        var fromTarget = ResolveCharacter(fromCharacterId);
        var targets = fromList.Where(predicate).ToList();
        foreach (var effect in targets)
        {
            fromList.Remove(effect);
            effect.Asset.OnRemoved(fromTarget, this);
            _effectsChanged.OnNext(fromCharacterId);
            TryApply(toCharacterId, effect.Asset, effect.Source); // 移しても付与したキャラは元のまま
        }
        return targets.Count;
    }

    public IReadOnlyList<ActiveStatusEffect> GetActiveEffects(string characterId) => GetOrCreateList(characterId);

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

    ActiveStatusEffect CreateActive(StatusEffectDataAsset effect, CharacterStatus source) => new(effect, _appliedOrderCounter++, source);
}
