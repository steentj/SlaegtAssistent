using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAssertions;
using SlaegtsAssistent.App.ViewModels;
using SlaegtsAssistent.App.Views;

namespace SlaegtsAssistent.App.Tests;

public sealed class MainWindowMenuTests
{
    [Fact]
    public Task MenuenBrugerSammeKommandoerOgRedigererDetFokuseredeFelt() => HeadlessTestApplication.RunAsync(() =>
    {
        var model = new MainWindowViewModel();
        var appMenu = NativeMenu.GetMenu(Application.Current!);
        var window = new MainWindow();
        var webView = window.FindControl<NativeWebView>("PreviewWebView")!;
        ((Panel)webView.Parent!).Children.Remove(webView);
        try
        {
            window.DataContext = model;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var search = window.GetLogicalDescendants().OfType<TextBox>()
                .Single(box => box.PlaceholderText == "Søg navn eller person-id");
            search.Text = "Anna";
            search.Focus();
            Dispatcher.UIThread.RunJobs();
            System.Windows.Input.ICommand openLog;
            if (OperatingSystem.IsMacOS())
            {
                var menu = NativeMenu.GetMenu(window)!;
                var file = ((NativeMenuItem)menu.Items[0]).Menu!;
                ((NativeMenuItem)file.Items[0]).Command.Should().BeSameAs(model.SelectGedcomFileCommand);
                ((NativeMenuItem)file.Items[1]).Command.Should().BeSameAs(model.ShowGedcomValidationCommand);
                ((NativeMenuItem)file.Items[2]).Command.Should().BeSameAs(model.SaveAllCommand);
                var edit = ((NativeMenuItem)menu.Items[1]).Menu!;
                ((NativeMenuItem)edit.Items[5]).Command!.Execute(null);
                var help = ((NativeMenuItem)menu.Items[2]).Menu!;
                openLog = help.Items.OfType<NativeMenuItem>().Single(item => item.Header == "Ollama-log…").Command!;
                NativeMenu.GetMenu(Application.Current!).Should().BeSameAs(appMenu);
                var settings = appMenu!.Items.OfType<NativeMenuItem>()
                    .Single(item => item.Header == "Indstillinger…");
                settings.Gesture!.Key.Should().Be(Key.OemComma);
                settings.Command.Should().BeSameAs(model.OpenSettingsCommand);
            }
            else
            {
                var menu = window.FindControl<Menu>("WindowMenu")!;
                var file = (MenuItem)menu.Items[0]!;
                ((MenuItem)file.Items[0]!).Command.Should().BeSameAs(model.SelectGedcomFileCommand);
                ((MenuItem)file.Items[1]!).Command.Should().BeSameAs(model.ShowGedcomValidationCommand);
                ((MenuItem)file.Items[2]!).Command.Should().BeSameAs(model.SaveAllCommand);
                var edit = (MenuItem)menu.Items[1]!;
                ((MenuItem)edit.Items[5]!).Command!.Execute(null);
                var help = (MenuItem)menu.Items[2]!;
                openLog = help.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Ollama-log…")).Command!;
                window.KeyBindings.Should().Contain(binding => binding.Gesture!.Key == Key.O && binding.Gesture.KeyModifiers == KeyModifiers.Control);
            }
            Math.Abs(search.SelectionEnd - search.SelectionStart).Should().Be(4);

            openLog.Execute(null);
            var logWindow = window.OwnedWindows.OfType<OllamaDebugLogWindow>().Should().ContainSingle().Which;
            var request = """{"model":"nimble:latest","state":["S\u00f8g i d\u00e5bsbogen"]}""";
            var response = """{"answers":{"source":"Pr\u00e6st\u00f8"}}""";
            model.OllamaLog.Add(new(DateTimeOffset.Now, "nimble:latest", "/v1/systemone", request, response, 200, null));
            const string gemma = """{"message":{"content":"{\"firstStep\":\"S\\u00f8g i d\\u00e5bsbogen\"}"}}""";
            model.OllamaLog.Add(new(DateTimeOffset.Now, "gemma4:12b", "/api/chat", "{}", gemma, 200, null));
            model.OllamaLog.Add(new(DateTimeOffset.Now, "gemma4:12b", "/api/chat", "{}", "Tjenesten svarer ikke.", 502, null));
            Dispatcher.UIThread.RunJobs();
            var nl = Environment.NewLine;
            logWindow.FindControl<TextBox>("LogText")!.Text.Should().StartWith("nimble:latest · POST /v1/systemone")
                .And.Contain($"Prompt (JSON){nl}{{{nl}  \"model\": \"nimble:latest\",{nl}  \"state\": [{nl}    \"Søg i dåbsbogen\"")
                .And.Contain($"Svar (HTTP 200){nl}{{{nl}  \"answers\": {{{nl}    \"source\": \"Præstø\"")
                .And.Contain($"Modellens JSON-indhold{nl}{{{nl}  \"firstStep\": \"Søg i dåbsbogen\"{nl}}}")
                .And.Contain($"Svar (HTTP 502){nl}Tjenesten svarer ikke.");
            logWindow.Close();
        }
        finally { window.Close(); }
        return Task.CompletedTask;
    });
}
