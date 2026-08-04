using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;
using VContainer.Unity;

public class EditUiDatabase : IAsyncStartable, IDisposable
{
    readonly ReactiveProperty<bool> _isLoadedEditUis = new(false);
    public ReadOnlyReactiveProperty<bool> IsLoadedEditUis => _isLoadedEditUis;
    public List<GameObject> EditUis {get; private set;}
    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var uis = await Addressables.LoadAssetsAsync<GameObject>("EditUi", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        EditUis = uis.ToList();
        _isLoadedEditUis.Value = true;
    }

    public void Dispose()
    {
        _isLoadedEditUis.Dispose();
    }
}
