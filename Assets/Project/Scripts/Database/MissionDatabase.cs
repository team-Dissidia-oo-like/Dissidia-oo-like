using UnityEngine;
using R3;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.UIElements;
using System.Linq;

public class MissionDatabase
{
    readonly Subject<List<MissionDataAsset>> _missionDataAssets = new();
    public Observable<List<MissionDataAsset>> MissionDataAsset => _missionDataAssets;

    public async UniTask LoadMissionDataAssetsAsync()
    {
        IList<MissionDataAsset> missions = await Addressables.LoadAssetsAsync<MissionDataAsset>("Mission", callback: null).Task.AsUniTask();
        _missionDataAssets.OnNext(missions.ToList());
    }
}
