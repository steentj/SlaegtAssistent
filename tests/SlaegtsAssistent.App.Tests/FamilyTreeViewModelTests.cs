using System.Collections.Specialized;
using FluentAssertions;
using SlaegtsAssistent.App.ViewModels;
using SlaegtsAssistent.Core.FamilyTrees;
using SlaegtsAssistent.Core.Gedcom;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SlaegtsAssistent.App.Services;
using SlaegtsAssistent.App.Views;

namespace SlaegtsAssistent.App.Tests;

public class FamilyTreeViewModelTests
{
    [Fact]
    public Task TreeView_ExpandsSuccessiveGenerations() => HeadlessTestApplication.RunAsync(async () =>
    {
        var workspace = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(workspace, "familie.ged");
        File.WriteAllText(path, """
            0 HEAD
            0 @I1@ INDI
            1 NAME Barn /Test/
            0 @I2@ INDI
            1 NAME Far /Test/
            0 @I3@ INDI
            1 NAME Bedstefar /Test/
            0 @I4@ INDI
            1 NAME Oldefar /Test/
            0 @I5@ INDI
            1 NAME Tipoldefar /Test/
            0 @F1@ FAM
            1 HUSB @I2@
            1 CHIL @I1@
            0 @F2@ FAM
            1 HUSB @I3@
            1 CHIL @I2@
            0 @F3@ FAM
            1 HUSB @I4@
            1 CHIL @I3@
            0 @F4@ FAM
            1 HUSB @I5@
            1 CHIL @I4@
            0 TRLR
            """);
        MainWindow? window = null;
        try
        {
            new FileSystemGedcomSnapshotStore().Save(workspace, path, new GedcomLoader().Load(path));
            new GraphSettingsStore(new AtomicFileWriter()).Save(workspace, "@I1@");
            var vm = new MainWindowViewModel { StandardMarkdownOutputFolder = workspace };
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 1200 };
            var webView = window.FindControl<NativeWebView>("PreviewWebView")!;
            ((Panel)webView.Parent!).Children.Remove(webView);
            window.Show();

            var tree = vm.FamilyTreeView;
            var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void DetectTree(object? sender, NotifyCollectionChangedEventArgs args)
            {
                if (tree.Roots.Count > 0) loaded.TrySetResult();
            }

            tree.Roots.CollectionChanged += DetectTree;
            try
            {
                vm.DocumentTabIndex = 0;
                await loaded.Task.WaitAsync(TimeSpan.FromSeconds(10));
            }
            finally { tree.Roots.CollectionChanged -= DetectTree; }

            var node = vm.FamilyTreeView.Roots[0].Children[0].Children[0];
            foreach (var (nextId, nextTitle) in new[]
            {
                ("@I3@", "#4 Bedstefar Test"),
                ("@I4@", "#8 Oldefar Test"),
                ("@I5@", "#16 Tipoldefar Test"),
            })
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var items = window.GetVisualDescendants().OfType<TreeViewItem>()
                    .Where(control => control.DataContext is FamilyTreeNodeViewModel).ToArray();
                var item = items.Should().ContainSingle(control => ReferenceEquals(control.DataContext, node),
                    "{0} skal kunne udfoldes blandt {1}", node.Title,
                    string.Join(", ", items.Select(control => ((FamilyTreeNodeViewModel)control.DataContext!).Title))).Which;
                node.Children.Should().ContainSingle().Which.Title.Should().Be("Indlæses…");
                item.IsExpanded.Should().BeFalse();

                item.IsExpanded = true;
                Dispatcher.UIThread.RunJobs();

                node.IsExpanded.Should().BeTrue();
                node = node.Children.Should().Contain(child => child.PersonId == nextId).Which;
                node.Title.Should().Be(nextTitle);
            }
        }
        finally
        {
            window?.Close();
            Directory.Delete(workspace, recursive: true);
        }
    });

    [Fact]
    public void Tree_StartsAtTwoLevelsAndPreservesExpandedBranchesWhenDirectionChanges()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".ged");
        File.WriteAllText(path, """
            0 HEAD
            0 @I1@ INDI
            1 NAME Rod /Person/
            0 @I2@ INDI
            1 NAME Far /Person/
            0 @I3@ INDI
            1 NAME Bedstefar /Person/
            0 @I4@ INDI
            1 NAME Barn /Person/
            0 @F1@ FAM
            1 HUSB @I2@
            1 CHIL @I1@
            0 @F2@ FAM
            1 HUSB @I3@
            1 CHIL @I2@
            0 @F3@ FAM
            1 HUSB @I1@
            1 CHIL @I4@
            0 TRLR
            """);
        try
        {
            var index = new FamilyTreeIndex(new GedcomLoader().Load(path));
            var vm = new FamilyTreeViewModel(_ => { }, _ => { }, _ => { });
            vm.SetTree(index, "@I1@");
            var root = vm.Roots.Should().ContainSingle().Subject;
            root.IsExpanded.Should().BeTrue();
            root.Children.Select(node => node.Title).Should().Equal("Forfædre", "Efterkommere");
            var ancestorGroup = root.Children[0];
            ancestorGroup.IsExpanded.Should().BeTrue();
            var father = ancestorGroup.Children[0];
            father.Title.Should().Contain("#2");
            father.IsExpanded.Should().BeFalse();
            father.IsExpanded = true;
            father.Children[0].Title.Should().Contain("#4");
            vm.DirectionIndex = 2;
            root.Children.Should().ContainSingle().Which.Title.Should().Be("Efterkommere");
            vm.DirectionIndex = 0;
            root.Children[0].Children[0].IsExpanded.Should().BeTrue();
            vm.SetTree(new FamilyTreeIndex(new GedcomLoader().Load(path)), "@I1@");
            vm.Roots[0].Children[0].Children[0].IsExpanded.Should().BeTrue();
            vm.SetTree(index, "@I2@");
            vm.Roots[0].Children[0].Children[0].IsExpanded.Should().BeFalse();
        }
        finally { File.Delete(path); }
    }
}
