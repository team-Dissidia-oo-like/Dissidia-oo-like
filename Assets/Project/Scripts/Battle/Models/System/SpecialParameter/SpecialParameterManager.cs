using System;
using System.Collections.Generic;
using System.Linq;
using R3;

// 特殊パラメータ(例: ボルテージ)は持続ターンで消えるバフ・デバフと異なり、
// 明示的なリセット以外では消えない永続カウンタとして扱う。
// 増減の条件(ターン経過・特定アビリティ使用など)はパラメータごとに異なるため、
// このクラス自体はトリガーを持たず、Increment/ResetAllの呼び出し元(各パラメータ固有の実装)に委ねる。
// キーはCharacterStatus.Id(=キャラクターデータアセットのId)なので、同じデータアセットのキャラが同じ戦闘に
// 複数体いると値を共有してしまう。現状は、味方は編成画面で同一キャラの重複選択ができず、敵も同一アセットを
// 複数配置したミッションが無いため問題にならない。StatusEffectManagerなど他のキャラID管理も同じ前提に立っている。
public class SpecialParameterManager
{
    readonly Dictionary<string, List<ActiveSpecialParameter>> _parametersByCharacterId = new();

    // そのキャラクターがこの特殊パラメータを持つことを登録する(戦闘開始時などに呼ぶ想定)。
    // 既に登録済みなら何もしない。
    public void Register(string characterId, SpecialParameterDataAsset parameter)
    {
        var list = GetOrCreateList(characterId);
        if (list.Any(p => p.Asset == parameter))
        {
            return;
        }
        list.Add(new ActiveSpecialParameter(parameter));
    }

    public int GetValue(string characterId, SpecialParameterDataAsset parameter)
    {
        var entry = GetOrCreateList(characterId).FirstOrDefault(p => p.Asset == parameter);
        return entry?.Value ?? parameter.InitialValue;
    }

    // 値の変化を購読する(頭上のボルテージの表示など)。購読した瞬間に今の値を流し、その後は値が変わるたびに流す(同じ値なら流さない)。
    // 未登録なら初期値を1回だけ流す
    public Observable<int> ObserveValue(string characterId, SpecialParameterDataAsset parameter)
    {
        var entry = GetOrCreateList(characterId).FirstOrDefault(p => p.Asset == parameter);
        return entry != null ? entry.ObservableValue : Observable.Return(parameter.InitialValue);
    }

    // 登録済みの特殊パラメータの値をamount分増減する(0〜MaxValueの範囲でクランプ)。未登録なら何もしない。
    public void Increment(string characterId, SpecialParameterDataAsset parameter, int amount = 1)
    {
        var entry = GetOrCreateList(characterId).FirstOrDefault(p => p.Asset == parameter);
        if (entry == null)
        {
            return;
        }
        entry.Value = Math.Clamp(entry.Value + amount, 0, parameter.MaxValue);
    }

    // 戦闘不能になった際に、そのキャラクターが持つ全ての特殊パラメータを初期値へ戻す(呼び出し元はSpecialParameterTriggerSystem)。
    public void ResetAll(string characterId)
    {
        foreach (var entry in GetOrCreateList(characterId))
        {
            entry.Value = entry.Asset.InitialValue;
        }
    }

    List<ActiveSpecialParameter> GetOrCreateList(string characterId)
    {
        if (!_parametersByCharacterId.TryGetValue(characterId, out var list))
        {
            list = new List<ActiveSpecialParameter>();
            _parametersByCharacterId[characterId] = list;
        }
        return list;
    }
}
