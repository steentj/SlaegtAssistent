using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using GedcomChecker.App.ViewModels;
using GedcomChecker.Core;

namespace GedcomChecker.App.Views;

internal sealed class DesktopFiles(Window owner) : IWorkspaceFiles
{
    public async Task<string?> OpenAsync(Texts texts)
    {
        var picked = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = texts["Open"],
            FileTypeFilter = [new FilePickerFileType(texts["GedcomFile"]) { Patterns = ["*.ged", "*.gedcom"] }]
        });
        return picked.FirstOrDefault()?.TryGetLocalPath();
    }

    public async Task<string?> SaveAsync(Texts texts, string title, string suggestedName, ExportFormat format)
    {
        var extension = Path.GetExtension(suggestedName);
        var picked = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = extension[1..],
            FileTypeChoices = [new FilePickerFileType(texts[format.ToString()]) { Patterns = ["*" + extension] }]
        });
        return picked?.TryGetLocalPath();
    }

    public Task CopyAsync(string text) => owner.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;

    public Task ShowDocumentAsync(Texts texts, GedcomDocument document, string fileName, int line)
    {
        var preview = new SourceWindow()
        {
            DataContext = new SourceViewModel(texts, document, fileName, line)
        };
        return preview.ShowDialog(owner);
    }
}
