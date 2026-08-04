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
    public Dictionary<EditMenuType, List<GameObject>> EditUiObjects {get; private set;}
    public GameObject BackObject {get; private set;}
    public GameObject SubmitObject {get; private set;}
    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var mission = Addressables.LoadAssetsAsync<GameObject>("MissionSelectMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var difficulty = Addressables.LoadAssetsAsync<GameObject>("DifficultySelectMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var home = Addressables.LoadAssetsAsync<GameObject>("HomeMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var character = Addressables.LoadAssetsAsync<GameObject>("CharacterSelectMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var enemyInformation = Addressables.LoadAssetsAsync<GameObject>("EnemyInformationMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var backObj = Addressables.LoadAssetAsync<GameObject>("BackMenuObject").Task.AsUniTask().AttachExternalCancellation(cancellation);
        var submitObj = Addressables.LoadAssetAsync<GameObject>("SubmitMenuObject").Task.AsUniTask().AttachExternalCancellation(cancellation);

        var (missionUis, difficultyUis, homeUis, characterUis, enemyInformationUis, backUi, submitUi) =
         await UniTask.WhenAll(mission, difficulty, home, character, enemyInformation, backObj, submitObj);

        EditUiObjects = new Dictionary<EditMenuType, List<GameObject>>();
        foreach (EditMenuType menuType in (EditMenuType[])Enum.GetValues(typeof(EditMenuType)))
        {
            EditUiObjects.Add(menuType, new List<GameObject>());
        }

        EditUiObjects[EditMenuType.MissionSelect] = missionUis.ToList();
        EditUiObjects[EditMenuType.DifficultySelect] = difficultyUis.ToList();
        EditUiObjects[EditMenuType.Home] = homeUis.ToList();
        EditUiObjects[EditMenuType.CharacterSelect] = characterUis.ToList();
        EditUiObjects[EditMenuType.EnemyInformation] = enemyInformationUis.ToList();

        BackObject = backUi;
        SubmitObject = submitUi;
        
        _isLoadedEditUis.Value = true;
    }
    public void Dispose()
    {
        _isLoadedEditUis.Dispose();
    }
}
