using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace WinX.Helpers;

internal static class PickerHelper
{
    private static IntPtr Hwnd =>
        App.MainWindow is null ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);

    public static async Task<StorageFolder?> PickFolderAsync()
    {
        var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.Desktop };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Hwnd);
        return await picker.PickSingleFolderAsync();
    }

    public static async Task<IReadOnlyList<StorageFile>> PickFilesAsync(params string[] types)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.Desktop };
        if (types.Length == 0) picker.FileTypeFilter.Add("*");
        else foreach (var t in types) picker.FileTypeFilter.Add(t);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Hwnd);
        return await picker.PickMultipleFilesAsync();
    }

    public static async Task<StorageFile?> PickSaveAsync(string suggestedName, string ext, string typeLabel)
    {
        var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.Desktop, SuggestedFileName = suggestedName };
        picker.FileTypeChoices.Add(typeLabel, new List<string> { ext });
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Hwnd);
        return await picker.PickSaveFileAsync();
    }
}
