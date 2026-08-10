using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public class EditMenu_ParentView : MonoBehaviour
{
    [SerializeField] List<ScreenRoot> _screenRoots = new List<ScreenRoot>();

    EditMenu_ViewModel _viewModel;

    [Inject]
    public void Construct(EditMenu_ViewModel editMenu_ViewModel)
    {
        _viewModel = editMenu_ViewModel;
    }

    Transform GetRoot(EditMenuType menuType)
    {
        foreach (ScreenRoot screenRoot in _screenRoots)
        {
            if (screenRoot.MenuType == menuType) return screenRoot.Root;
        }

        Debug.LogError($"MenuType: {menuType} に対応するScreenRootが設定されていません");
        return null;
    }
}

[Serializable]
public class ScreenRoot
{
    [SerializeField] EditMenuType _menuType;
    [SerializeField] Transform _root;

    public EditMenuType MenuType => _menuType;
    public Transform Root => _root;
}
