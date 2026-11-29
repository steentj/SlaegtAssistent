using GedcomChecker.Core;

namespace GedcomChecker.App.ViewModels;

public interface IWorkspaceFiles
{
    Task<string?> OpenAsync(Texts texts);
    Task<string?> SaveAsync(Texts texts, string title, string suggestedName, ExportFormat format);
    Task CopyAsync(string text);
    Task ShowDocumentAsync(Texts texts, GedcomDocument document, string fileName, int line);
}
