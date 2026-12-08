using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using SlaegtsAssistent.Core.FamilyTrees;

namespace SlaegtsAssistent.App.Views;

public sealed class FamilyTreeDiagramView : ScrollViewer
{
    private const double MarginSize = 24;
    private const double PersonGap = 28;
    private static readonly IBrush MaleFill = new SolidColorBrush(Color.Parse("#EAF4FF"));
    private static readonly IBrush FemaleFill = new SolidColorBrush(Color.Parse("#FFF0F1"));
    private static readonly IBrush UnknownFill = new SolidColorBrush(Color.Parse("#F2F3F4"));
    private static readonly IBrush Outline = new SolidColorBrush(Color.Parse("#64748B"));
    private readonly Canvas _canvas = new() { Width = 0, Height = 0 };
    private bool _centerPending;
    private Point _probandCenter;
    private (string Key, Point Position, Vector Offset)? _anchor;
    private (Vector Offset, Button Button)? _pendingAnchor;

    public static readonly StyledProperty<FamilyTreeDiagram?> DiagramProperty =
        AvaloniaProperty.Register<FamilyTreeDiagramView, FamilyTreeDiagram?>(nameof(Diagram));

    public static readonly StyledProperty<bool> IsHorizontalProperty =
        AvaloniaProperty.Register<FamilyTreeDiagramView, bool>(nameof(IsHorizontal));

    public static readonly StyledProperty<ICommand?> ToggleCommandProperty =
        AvaloniaProperty.Register<FamilyTreeDiagramView, ICommand?>(nameof(ToggleCommand));

    public static readonly StyledProperty<ICommand?> OpenPersonCommandProperty =
        AvaloniaProperty.Register<FamilyTreeDiagramView, ICommand?>(nameof(OpenPersonCommand));

    public FamilyTreeDiagramView()
    {
        Content = _canvas;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        LayoutUpdated += CenterProband;
    }

    public FamilyTreeDiagram? Diagram
    {
        get => GetValue(DiagramProperty);
        set => SetValue(DiagramProperty, value);
    }

    public bool IsHorizontal
    {
        get => GetValue(IsHorizontalProperty);
        set => SetValue(IsHorizontalProperty, value);
    }

    public ICommand? ToggleCommand
    {
        get => GetValue(ToggleCommandProperty);
        set => SetValue(ToggleCommandProperty, value);
    }

    public ICommand? OpenPersonCommand
    {
        get => GetValue(OpenPersonCommandProperty);
        set => SetValue(OpenPersonCommandProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(ScrollViewer);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DiagramProperty || change.Property == IsHorizontalProperty)
            Rebuild();
    }

    private void Rebuild()
    {
        _canvas.Children.Clear();
        _canvas.Width = _canvas.Height = 0;
        _centerPending = false;
        _pendingAnchor = null;
        if (Diagram is not { Nodes.Count: > 0 } diagram) return;

        var horizontalAxis = !IsHorizontal;
        var connections = new FamilyTreeConnections(diagram, horizontalAxis);
        HorizontalContentAlignment = horizontalAxis ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        var bubbles = diagram.Nodes.Select(CreateBubble).ToArray();
        foreach (var bubble in bubbles) bubble.Measure(Size.Infinity);

        var generations = Enumerable.Range(0, diagram.Nodes.Count).GroupBy(node => diagram.Nodes[node].Generation)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var bounds = new Rect[bubbles.Length];
        double Length(int node) => horizontalAxis ? bubbles[node].DesiredSize.Width : bubbles[node].DesiredSize.Height;
        double Breadth(int node) => horizontalAxis ? bubbles[node].DesiredSize.Height : bubbles[node].DesiredSize.Width;
        var thicknesses = Enumerable.Range(0, diagram.Nodes.Count).GroupBy(Column)
            .ToDictionary(group => group.Key, group => group.Max(Length));
        var positions = new Dictionary<int, double> { [0] = 0 };
        foreach (var column in thicknesses.Keys.Where(column => column != 0).OrderBy(Math.Abs))
        {
            var direction = Math.Sign(column);
            var previous = column - direction;
            positions[column] = positions[previous] + direction * (connections.Gap(Math.Min(column, previous)) + (thicknesses[previous] + thicknesses[column]) / 2);
        }
        var rootParents = diagram.Edges.Where(edge => edge.Child == 0).Select(edge => edge.Parent).ToArray();
        var siblingParents = diagram.Edges.Where(edge => diagram.Nodes[edge.Child].IsSibling).ToLookup(edge => edge.Child);

        Place(0, 0, 0);
        var crossOffsets = new[] { Breadth(0) / 2, Breadth(0) / 2 };
        var partnerSide = 1;
        foreach (var node in generations[0].Where(node => diagram.Nodes[node].IsPartner))
        {
            PlaceBesideProband(node, partnerSide);
            partnerSide = 1 - partnerSide;
        }
        foreach (var node in generations[0].Where(node => diagram.Nodes[node].IsSibling).OrderBy(node => siblingParents[node].Count()))
        {
            var parents = siblingParents[node].ToArray();
            var side = parents.Length == 1 && rootParents.Length == 2
                ? Array.IndexOf(rootParents, parents[0].Parent)
                : crossOffsets[0] <= crossOffsets[1] ? 0 : 1;
            PlaceBesideProband(node, side);
        }

        PlaceGenerations(-1);
        PlaceGenerations(1);

        var left = (horizontalAxis ? -bounds.Min(rect => rect.Left) : bounds.Max(rect => Math.Max(-rect.Left, rect.Right))) + MarginSize;
        var partnerSpace = connections.NeedsPartnerSpace ? FamilyTreeConnections.MinimumGap : 0;
        var right = horizontalAxis ? bounds.Max(rect => rect.Right) + MarginSize + partnerSpace : left;
        var halfHeight = bounds.Max(rect => Math.Max(-rect.Top, rect.Bottom)) + MarginSize + (horizontalAxis ? 0 : partnerSpace);
        _canvas.Width = left + right;
        _canvas.Height = halfHeight * 2;
        var translation = new Vector(left, halfHeight);
        _probandCenter = bounds[0].Center + translation;

        var lines = connections.Draw(positions, thicknesses, bounds, horizontalAxis, translation);
        _canvas.Children.Add(new Path
        {
            Data = lines, Stroke = Brushes.Black, StrokeThickness = 1.25, IsHitTestVisible = false
        });

        for (var node = 0; node < bubbles.Length; node++)
        {
            var position = bounds[node].Position + translation;
            Canvas.SetLeft(bubbles[node], position.X);
            Canvas.SetTop(bubbles[node], position.Y);
            _canvas.Children.Add(bubbles[node]);
            if (_anchor is { } anchor && diagram.Nodes[node].Key == anchor.Key
                && bubbles[node].Child is Grid grid && grid.Children.OfType<Button>().FirstOrDefault() is { } button)
                _pendingAnchor = (anchor.Offset + (position - anchor.Position), button);
        }
        _centerPending = true;

        int Column(int node) => FamilyTreeConnections.Column(diagram.Nodes[node].Generation, horizontalAxis);
        Point At(double axis, double cross) => horizontalAxis ? new(axis, cross) : new(cross, axis);

        void Place(int node, double generationAxis, double crossAxis)
        {
            var center = At(generationAxis, crossAxis);
            var size = bubbles[node].DesiredSize;
            bounds[node] = new Rect(center.X - size.Width / 2, center.Y - size.Height / 2, size.Width, size.Height);
        }

        void PlaceBesideProband(int node, int side)
        {
            var breadth = Breadth(node);
            var position = crossOffsets[side] + PersonGap + breadth / 2;
            Place(node, 0, side == 0 ? -position : position);
            crossOffsets[side] += PersonGap + breadth;
        }

        void PlaceGenerations(int direction)
        {
            for (var generation = direction; generations.TryGetValue(generation, out var nodes); generation += direction)
            {
                var breadth = nodes.Sum(Breadth) + (nodes.Length - 1) * PersonGap;
                var crossAxis = -breadth / 2;
                foreach (var node in nodes)
                {
                    var size = Breadth(node);
                    Place(node, positions[Column(node)], crossAxis + size / 2);
                    crossAxis += size + PersonGap;
                }
            }
        }
    }

    private Border CreateBubble(FamilyTreeDiagramNode node)
    {
        var label = node.Label;
        var bubble = new Border
        {
            Width = node.IsSibling ? 180 : 248,
            Padding = node.IsSibling ? new Thickness(8, 5) : new Thickness(12, 9),
            CornerRadius = new CornerRadius(10),
            BorderBrush = Outline,
            BorderThickness = new Thickness(node.Generation == 0 && !node.IsSibling && !node.IsPartner ? 2 : 1),
            Background = node.Person.Sex?.Trim().ToUpperInvariant() switch
            {
                "M" => MaleFill,
                "F" => FemaleFill,
                _ => UnknownFill
            },
        };
        var text = new TextBlock
        {
            Text = label,
            FontSize = node.IsSibling ? 12 : 14,
            Foreground = Brushes.Black,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (node.CanToggle)
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
            var action = node.IsExpanded ? "Fold ind" : "Fold ud";
            var button = new Button
            {
                Content = node.IsExpanded ? "−" : "+",
                Width = 24,
                Height = 24,
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(button, $"{action} for {node.Person.Name}");
            button.Click += (_, _) =>
            {
                if (ToggleCommand?.CanExecute(node) != true) return;
                _anchor = (node.Key, new Point(Canvas.GetLeft(bubble), Canvas.GetTop(bubble)), Offset);
                try { ToggleCommand.Execute(node); }
                finally { _anchor = null; }
            };
            Grid.SetColumn(button, 1);
            grid.Children.Add(text);
            grid.Children.Add(button);
            bubble.Child = grid;
        }
        else
        {
            bubble.Child = text;
        }
        AutomationProperties.SetName(bubble, label);
        ToolTip.SetTip(bubble, CreatePersonTip(node.Person));
        ToolTip.SetShowDelay(bubble, 500);
        ToolTip.SetBetweenShowDelay(bubble, -1);
        bubble.DoubleTapped += (_, args) =>
        {
            if (args.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) is not null) return;
            if (OpenPersonCommand?.CanExecute(node.Person.Id) != true) return;
            args.Handled = true;
            OpenPersonCommand.Execute(node.Person.Id);
        };
        return bubble;
    }

    private static TextBlock CreatePersonTip(FamilyTreePerson person)
    {
        var lines = new List<string>
        {
            $"Fødselssted: {person.BirthPlace}",
            $"Dødssted: {person.DeathPlace}"
        };
        AddEvents("Vielser", person.Marriages);
        AddEvents("Folketællinger", person.CensusEntries);
        return new TextBlock { Text = string.Join("\n", lines), MaxWidth = 380, TextWrapping = TextWrapping.Wrap };

        void AddEvents(string title, IReadOnlyList<FamilyTreeEvent> events)
        {
            if (events.Count == 0)
            {
                lines.Add($"{title}: Ukendt");
                return;
            }
            lines.Add(title);
            lines.AddRange(events.Select(item => $"• {item.Year} – {item.Place}"));
        }
    }

    private void CenterProband(object? sender, EventArgs args)
    {
        if (!_centerPending || Viewport.Width <= 0 || Viewport.Height <= 0
            || Extent.Width + 1 < _canvas.Width || Extent.Height + 1 < _canvas.Height) return;

        _centerPending = false;
        if (_pendingAnchor is { } anchor)
        {
            _pendingAnchor = null;
            anchor.Button.Focus();
            Offset = anchor.Offset;
        }
        else
        {
            Offset = new Vector(Math.Max(0, _probandCenter.X - Viewport.Width / 2),
                Math.Max(0, _probandCenter.Y - Viewport.Height / 2));
        }
    }
}
