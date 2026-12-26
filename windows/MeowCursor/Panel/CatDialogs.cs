using Microsoft.Win32;
using MeowCursor.Core.Coats;

namespace MeowCursor.Panel;

/// <summary>The Windows dialogs for opening and saving cat files.</summary>
internal static class CatDialogs
{
    public static void Import(PanelContext context)
    {
        var dialog = new OpenFileDialog
        {
            Multiselect = true,
            CheckFileExists = true,
            Filter = $"{context.Texts["win.files"]} (*{CatFile.Extension};*.json)|*{CatFile.Extension};*.json",
        };
        if (dialog.ShowDialog() == true) _ = context.ImportAsync(dialog.FileNames);
    }

    public static void Export(PanelContext context)
    {
        var name = string.Concat(context.Cat.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)).TrimEnd('.', ' ');
        var dialog = new SaveFileDialog
        {
            FileName = (name.Length == 0 ? "cat" : name) + CatFile.Extension,
            DefaultExt = CatFile.Extension,
            AddExtension = true,
            OverwritePrompt = true,
            Filter = $"{context.Texts["win.files"]} (*{CatFile.Extension})|*{CatFile.Extension}",
        };
        if (dialog.ShowDialog() == true) context.Export(dialog.FileName);
    }
}
