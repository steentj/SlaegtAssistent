using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using SlaegtsAssistent.App.Services;
using SlaegtsAssistent.App.ViewModels;
using SlaegtsAssistent.App.Views;
using SlaegtsAssistent.Core.Gedcom;

namespace SlaegtsAssistent.App.Tests;

public sealed class FamilyTreeDiagramUiTests
{
    [Fact]
    public Task GrafiskTræFølgerProbandOgSkifterRetningMedSammeGenerationsdybde() =>
        HeadlessTestApplication.RunAsync(async () =>
        {
            var workspace = Directory.CreateTempSubdirectory().FullName;
            var path = Path.Combine(workspace, "familie.ged");
            File.WriteAllText(path, """
                0 HEAD
                0 @I1@ INDI
                1 NAME Proband
                0 @I2@ INDI
                1 NAME Far
                1 SEX M
                0 @I3@ INDI
                1 NAME Mor
                1 SEX F
                0 @I4@ INDI
                1 NAME Søster
                1 SEX F
                0 @I5@ INDI
                1 NAME Halvsøster
                0 @I6@ INDI
                1 NAME Bedstefar
                0 @I7@ INDI
                1 NAME Barn
                0 @I8@ INDI
                1 NAME Barnebarn
                0 @I9@ INDI
                1 NAME Partner
                0 @I10@ INDI
                1 NAME Tidligere partner
                0 @F1@ FAM
                1 HUSB @I2@
                1 WIFE @I3@
                1 CHIL @I1@
                1 CHIL @I4@
                0 @F2@ FAM
                1 HUSB @I2@
                1 CHIL @I5@
                0 @F3@ FAM
                1 HUSB @I6@
                1 CHIL @I2@
                0 @F4@ FAM
                1 HUSB @I1@
                1 WIFE @I9@
                1 CHIL @I7@
                0 @F5@ FAM
                1 HUSB @I7@
                1 CHIL @I8@
                0 @F6@ FAM
                1 HUSB @I8@
                1 CHIL @I7@
                0 @F7@ FAM
                1 HUSB @I1@
                1 WIFE @I10@
                0 @F8@ FAM
                1 HUSB @I1@
                1 WIFE @I9@
                0 TRLR
                """);
            MainWindow? window = null;
            try
            {
                var tree = new GedcomLoader().Load(path);
                new FileSystemGedcomSnapshotStore().Save(workspace, path, tree);
                new GraphSettingsStore(new AtomicFileWriter()).Save(workspace, "@I1@");

                var vm = new MainWindowViewModel { StandardMarkdownOutputFolder = workspace };
                window = new MainWindow { DataContext = vm, Width = 1050, Height = 680 };
                var webView = window.FindControl<NativeWebView>("PreviewWebView")!;
                ((Panel)webView.Parent!).Children.Remove(webView);
                window.Show();
                vm.DocumentTabIndex = 0;
                await vm.RefreshGraphCommand.ExecuteAsync(null);
                UpdateLayout();

                var tab = (TabControl)window.FindControl<TabItem>("GraphTab")!.Content!;
                tab.Items.Cast<TabItem>().Select(item => item.Header).Should().Equal("Slægtstræ", "Personnetværk");
                tab.SelectedIndex.Should().Be(0);
                var view = tab.GetVisualDescendants().OfType<FamilyTreeDiagramView>().Single();
                CheckExportDialog("Eksportér slægtstræ…", "Eksportér slægtstræ");
                CheckExportDialog("Udskriv…", "Udskriv slægtstræ");
                var canvas = (Canvas)view.Content!;
                var model = vm.FamilyTreeDiagramView;
                var diagram = model.Diagram!;
                diagram.Nodes.Select(node => node.Person.Name).Should().Contain(["Far", "Mor", "Søster", "Halvsøster", "Barn"]);
                var siblingEdges = diagram.Edges.Where(edge => diagram.Nodes[edge.Child].IsSibling)
                    .Select(edge => (diagram.Nodes[edge.Parent].Person.Name, diagram.Nodes[edge.Child].Person.Name));
                siblingEdges.Should().BeEquivalentTo([("Far", "Søster"), ("Mor", "Søster"), ("Far", "Halvsøster")]);

                var root = Bubble("Proband");
                var father = Bubble("Far");
                var sibling = Bubble("Søster");
                Text(root).Text.Should().StartWith("1 Proband (");
                Text(father).Text.Should().StartWith("#2 Far (");
                Text(Bubble("Mor")).Text.Should().StartWith("#3 Mor (");
                Text(Bubble("Barn")).Text.Should().StartWith("1.1 Barn (");
                Text(sibling).Text.Should().StartWith("Søster (");
                Canvas.GetLeft(father).Should().BeGreaterThan(Canvas.GetLeft(root));
                Canvas.GetLeft(Bubble("Barn")).Should().BeLessThan(Canvas.GetLeft(root));
                Canvas.GetLeft(Bubble("Partner")).Should().Be(Canvas.GetLeft(root));
                Canvas.GetLeft(Bubble("Tidligere partner")).Should().Be(Canvas.GetLeft(root));
                Canvas.GetTop(Bubble("Partner")).Should().BeGreaterThan(Canvas.GetTop(root));
                Canvas.GetTop(Bubble("Tidligere partner")).Should().BeLessThan(Canvas.GetTop(root));
                CheckPartners();
                sibling.Bounds.Width.Should().BeLessThan(root.Bounds.Width);
                Text(sibling).FontSize.Should().BeLessThan(Text(root).FontSize);
                CheckSpacing();
                ((ISolidColorBrush)father.Background!).Color.Should().Be(Color.Parse("#EAF4FF"));
                ((ISolidColorBrush)sibling.Background!).Color.Should().Be(Color.Parse("#FFF0F1"));
                ((ISolidColorBrush)root.Background!).Color.Should().Be(Color.Parse("#F2F3F4"));
                root.CornerRadius.TopLeft.Should().BeGreaterThan(0);
                var lines = canvas.Children.OfType<Avalonia.Controls.Shapes.Path>().Single();
                lines.Stroke.Should().Be(Brushes.Black);
                lines.StrokeDashArray.Should().BeNullOrEmpty();
                lines.RenderedGeometry!.Bounds.Should().Be(lines.Data!.Bounds);

                ClickToggle("Far", "+");
                model.Diagram!.Nodes.Select(node => node.Person.Name).Should().Contain("Bedstefar").And.NotContain("Barnebarn");
                Text(Bubble("Bedstefar")).Text.Should().StartWith("#4 Bedstefar (");
                Canvas.GetLeft(Bubble("Bedstefar")).Should().BeGreaterThan(Canvas.GetLeft(Bubble("Far")));
                ClickToggle("Barn", "+");
                model.Diagram!.Nodes.Select(node => node.Generation).Distinct().Should().BeEquivalentTo([-2, -1, 0, 1, 2]);
                Bubble("Barnebarn").Child.Should().BeOfType<TextBlock>();
                ClickToggle("Proband", "−");
                model.Diagram!.Nodes.Select(node => node.Person.Name).Should().Equal("Proband", "Partner", "Tidligere partner");
                ClickToggle("Proband", "+");
                model.Diagram!.Nodes.Select(node => node.Person.Name).Should().Contain(["Bedstefar", "Barnebarn"]);
                Text(Bubble("Barnebarn")).Text.Should().StartWith("1.1.1 Barnebarn (");
                ClickToggle("Far", "−");
                model.Diagram!.Nodes.Select(node => node.Person.Name).Should().Contain("Barnebarn").And.NotContain("Bedstefar");
                ClickToggle("Far", "+");

                var direction = tab.GetVisualDescendants().OfType<ComboBox>().Single();
                direction.SelectedIndex = 1;
                UpdateLayout();
                CheckPartners();
                model.Diagram!.Nodes.Select(node => node.Generation).Should().OnlyContain(generation => generation <= 0);
                CheckExportDialog("Eksportér slægtstræ…", "Eksportér slægtstræ", showDescendants: false);
                direction.SelectedIndex = 2;
                UpdateLayout();
                CheckPartners();
                model.Diagram!.Nodes.Select(node => node.Generation).Should().OnlyContain(generation => generation >= 0);
                CheckExportDialog("Udskriv…", "Udskriv slægtstræ", showAncestors: false);
                direction.SelectedIndex = 0;
                UpdateLayout();
                model.Diagram!.Nodes.Select(node => node.Person.Name).Should().Contain(["Bedstefar", "Barnebarn"]);
                Text(Bubble("Barnebarn")).Text.Should().StartWith("1.1.1 Barnebarn (");

                var radios = tab.GetVisualDescendants().OfType<RadioButton>().ToArray();
                var horizontal = radios.Single(button => Equals(button.Content, "Vandret"));
                horizontal.IsChecked = true;
                UpdateLayout();
                view.IsHorizontal.Should().BeTrue();
                Canvas.GetTop(Bubble("Far")).Should().BeLessThan(Canvas.GetTop(Bubble("Proband")));
                Canvas.GetTop(Bubble("Barnebarn")).Should().BeGreaterThan(Canvas.GetTop(Bubble("Proband")));
                (Canvas.GetTop(Bubble("Partner")) + Bubble("Partner").Bounds.Height / 2)
                    .Should().Be(Canvas.GetTop(Bubble("Proband")) + Bubble("Proband").Bounds.Height / 2);
                Canvas.GetLeft(Bubble("Partner")).Should().BeGreaterThan(Canvas.GetLeft(Bubble("Proband")));
                Canvas.GetLeft(Bubble("Tidligere partner")).Should().BeLessThan(Canvas.GetLeft(Bubble("Proband")));
                CheckSpacing();
                view.Extent.Height.Should().BeGreaterThan(view.Viewport.Height);
                view.Offset = new Vector(0, view.Extent.Height);
                view.Offset.Y.Should().BeGreaterThan(0);

                radios.Single(button => Equals(button.Content, "Lodret")).IsChecked = true;
                UpdateLayout();
                view.IsHorizontal.Should().BeFalse();
                view.Extent.Width.Should().BeGreaterThan(view.Viewport.Width);
                view.Offset.X.Should().BeGreaterThan(0);
                view.Offset = new Vector(view.Extent.Width, 0);
                view.Offset.X.Should().BeGreaterThan(0);

                vm.PersonGraph.ProbandId = "@I3@";
                model.Diagram!.Nodes[0].Person.Name.Should().Be("Mor");
                model.ProbandText.Should().Be("Proband: Mor");
                vm.StandardMarkdownOutputFolder = string.Empty;
                await vm.RefreshGraphCommand.ExecuteAsync(null);
                model.Diagram!.Nodes.Should().BeEmpty();

                void UpdateLayout()
                {
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }

                void CheckPartners()
                {
                    model.Diagram!.Nodes.Where(node => node.IsPartner).Select(node => node.Person.Name)
                        .Should().Equal("Partner", "Tidligere partner");
                }

                void CheckExportDialog(string buttonText, string title, bool showAncestors = true, bool showDescendants = true)
                {
                    var button = tab.GetVisualDescendants().OfType<Button>().Single(control => Equals(control.Content, buttonText));
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var dialog = window.OwnedWindows.OfType<FamilyTreeExportWindow>().Should().ContainSingle().Which;
                    try
                    {
                        dialog.Title.Should().Be(title);
                        var export = (FamilyTreeExportViewModel)dialog.DataContext!;
                        export.Plan!.Root.Id.Should().Be("@I1@");
                        export.ShowAncestors.Should().Be(showAncestors);
                        export.ShowDescendants.Should().Be(showDescendants);
                        export.Plan.Rows.Single(row => row.Generation == 0).Cells.Where(cell => cell.IsPartner)
                            .Select(cell => cell.Person!.Name).Should().Equal("Partner", "Tidligere partner");
                    }
                    finally
                    {
                        dialog.Close();
                        UpdateLayout();
                    }
                }

                void ClickToggle(string name, string symbol)
                {
                    var toggle = ((Grid)Bubble(name).Child!).Children.OfType<Button>().Single();
                    toggle.Content.Should().Be(symbol);
                    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    UpdateLayout();
                    ((Grid)Bubble(name).Child!).Children.OfType<Button>().Single().IsFocused.Should().BeTrue();
                }

                void CheckSpacing()
                {
                    var people = new[] { Bubble("Proband"), Bubble("Søster"), Bubble("Halvsøster") }
                        .Select(bubble => new Rect(new Point(Canvas.GetLeft(bubble), Canvas.GetTop(bubble)), bubble.Bounds.Size))
                        .OrderBy(bounds => view.IsHorizontal ? bounds.X : bounds.Y).ToArray();
                    for (var i = 1; i < people.Length; i++)
                    {
                        var gap = view.IsHorizontal ? people[i].Left - people[i - 1].Right : people[i].Top - people[i - 1].Bottom;
                        gap.Should().BeGreaterThan(20);
                    }
                }

                Border Bubble(string name) => canvas.Children.OfType<Border>().Single(border =>
                    Text(border).Text!.Contains(name + " (", StringComparison.Ordinal));

                static TextBlock Text(Border bubble) => bubble.Child is Grid grid
                    ? grid.Children.OfType<TextBlock>().Single()
                    : (TextBlock)bubble.Child!;
            }
            finally
            {
                window?.Close();
                Directory.Delete(workspace, recursive: true);
            }
        });
}
