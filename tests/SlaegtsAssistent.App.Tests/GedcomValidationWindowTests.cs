using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.VisualTree;
using FluentAssertions;
using GedcomChecker.Presentation.ViewModels;
using GedcomChecker.Presentation.Views;
using SlaegtsAssistent.App.Services;
using SlaegtsAssistent.App.Views;

namespace SlaegtsAssistent.App.Tests;

public sealed class GedcomValidationWindowTests
{
    [Fact]
    public Task GedcomkontrolÅbnerUdenImportOgKanGenbruges() => HeadlessTestApplication.RunAsync(async () =>
    {
        var files = Directory.CreateTempSubdirectory("gedcomkontrol-");
        var path = Path.Combine(files.FullName, "prøve.ged");
        await File.WriteAllTextAsync(path, """
            0 HEAD
            1 GEDC
            2 VERS 7.0.18
            1 _EKSPORT
            0 @I1@ INDI
            1 BIRT
            2 DATE 31 FEB 1900
            0 TRLR
            """);
        var original = await File.ReadAllBytesAsync(path);
        var owner = new Window();
        var service = new AvaloniaGedcomValidationService(new ClassicDesktopStyleApplicationLifetime { MainWindow = owner });
        owner.Show();
        try
        {
            service.Show(null, (_, _) => null);
            var window = service.CurrentWindow;
            window.Should().NotBeNull();
            var workspace = window!.DataContext.Should().BeOfType<WorkspaceViewModel>().Subject;
            window.FindControl<Border>("ActiveFilePanel")!.IsVisible.Should().BeFalse();
            workspace.AllowLanguageSelection.Should().BeFalse();

            service.Show(path, (_, _) => null);
            service.CurrentWindow.Should().BeSameAs(window);
            window.FindControl<TextBlock>("ActiveFileName")!.Text.Should().Contain("prøve.ged");
            workspace.HasAnalysis.Should().BeFalse();

            await workspace.LoadAsync(path);
            workspace.Status.Should().Contain("prøve.ged").And.Contain("7.0.18");
            window.GetVisualDescendants().OfType<ValidationView>().Should().ContainSingle();
            var dates = workspace.FindingEntries.Should().ContainSingle(entry => entry.Row.Rule == "SYN-008").Which;
            dates.Message.Should().Be("Ugyldige datoformater");
            dates.IsGroup.Should().BeTrue();
            dates.IsExpanded.Should().BeFalse();
            workspace.SelectedFindingEntry = dates;
            workspace.OpenPersonEditorCommand.CanExecute(null).Should().BeFalse();
            var extensions = workspace.FindingEntries.Last();
            extensions.Message.Should().Be("Brugerdefinerede tags");
            extensions.IsGroup.Should().BeTrue();
            extensions.IsExpanded.Should().BeFalse();
            workspace.ToggleFindingGroupCommand.Execute(extensions);
            workspace.FindingEntries.Last().Message.Should().Be("1 _EKSPORT");
            (await File.ReadAllBytesAsync(path)).Should().Equal(original);

            await workspace.LoadAsync(Path.Combine(files.FullName, "mangler.ged"));
            workspace.StatusNote.Should().Contain("læses");
            workspace.OpenCommand.CanExecute(null).Should().BeTrue();
            workspace.Status.Should().Contain("prøve.ged");
            owner.Close();
            service.CurrentWindow.Should().BeNull();
            window.IsVisible.Should().BeFalse();
        }
        finally
        {
            owner.Close();
            files.Delete(recursive: true);
        }
    });
}
