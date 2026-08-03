using UnityEngine;
using R3;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.UIElements;
using System.Linq;
using VContainer.Unity;
using System.Threading;

public class MissionDatabase : IAsyncStartable
{
    public List<MissionDataAsset> Missions {get; private set;}

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var missions = await Addressables.LoadAssetsAsync<MissionDataAsset>("Mission", callback: null).Task.AsUniTask();
        Missions = missions.ToList();
    }
}
