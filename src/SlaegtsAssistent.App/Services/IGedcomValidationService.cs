using System;

namespace SlaegtsAssistent.App.Services;

public interface IGedcomValidationService
{
    void Show(string? activeFilePath, Func<string, string, string?> openPersonInEditor);
}
