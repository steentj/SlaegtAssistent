using Avalonia;
using Avalonia.Media;
using FluentAssertions;
using SlaegtsAssistent.App.Views;
using SlaegtsAssistent.Core.FamilyTrees;

namespace SlaegtsAssistent.App.Tests;

public sealed class FamilyTreeDiagramConnectionsTests
{
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    [InlineData(false, 3)]
    public Task PartnerstregenErLigeIndtilEnAndenBobleStårIVejen(bool horizontalAxis, int partnerCount) =>
        HeadlessTestApplication.RunAsync(() =>
        {
            var nodes = Enumerable.Range(0, partnerCount + 1).Select(index => new FamilyTreeDiagramNode(
                new(index.ToString(), $"Person {index}", "", "", "", ""), 0) { IsPartner = index > 0 }).ToArray();
            var connections = new FamilyTreeConnections(new FamilyTreeDiagram(nodes, []), horizontalAxis);
            var bounds = new[] { Bubble(0), Bubble(60), Bubble(-60), Bubble(120) };
            var geometry = connections.Draw(new Dictionary<int, double> { [0] = 50 },
                new Dictionary<int, double> { [0] = 100 }, bounds, horizontalAxis, default);
            var pen = new Pen(Brushes.Black, 1.25);

            geometry.StrokeContains(pen, At(50, 45)).Should().BeTrue();
            geometry.StrokeContains(pen, At(54, 45)).Should().BeFalse();
            geometry.StrokeContains(pen, At(50, -15)).Should().Be(partnerCount >= 2);
            geometry.StrokeContains(pen, At(50, 105)).Should().BeFalse();
            geometry.StrokeContains(pen, At(horizontalAxis ? 132 : -32, 105)).Should().Be(partnerCount == 3);
            return Task.CompletedTask;

            Point At(double axis, double cross) => horizontalAxis ? new(axis, cross) : new(cross, axis);
            Rect Bubble(double cross) => new(At(0, cross), horizontalAxis ? new Size(100, 30) : new Size(30, 100));
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ToForældreparDelerIkkeSporOgKrydsErAdskilt(bool growsRight) =>
        HeadlessTestApplication.RunAsync(() =>
        {
            var nodes = new[] { -1, -1, -2, -2, -2, -2 }
                .Select((generation, index) => new FamilyTreeDiagramNode(
                    new(index.ToString(), $"Person {index}", "", "", "", ""), generation)).ToArray();
            var diagram = new FamilyTreeDiagram(nodes, [new(2, 0), new(3, 0), new(4, 1), new(5, 1)]);
            var connections = new FamilyTreeConnections(diagram, growsRight);
            var column = growsRight ? 1 : -2;
            var gap = connections.Gap(column);
            var bounds = new[]
            {
                Bubble(0, 145), Bubble(0, 85), Bubble(100 + gap, 20),
                Bubble(100 + gap, 55), Bubble(100 + gap, 185), Bubble(100 + gap, 145)
            };
            var routes = connections.RouteCorridor(column, 100, 100 + gap, growsRight, bounds);
            var first = routes[0];
            var second = routes[1];

            first.Legs.Select(leg => leg.Node).Should().Equal(0, 2, 3);
            second.Legs.Select(leg => leg.Node).Should().Equal(1, 4, 5);
            (second.Track - first.Track).Should().BeGreaterThanOrEqualTo(24);
            routes.SelectMany(route => route.Legs).Select(leg => leg.Cross).Should().OnlyHaveUniqueItems();

            var geometry = connections.Draw(
                new Dictionary<int, double> { [column] = 50, [column + 1] = 150 + gap },
                new Dictionary<int, double> { [column] = 100, [column + 1] = 100 },
                bounds, growsRight, default);
            var pen = new Pen(Brushes.Black, 1.25);
            var interrupted = growsRight ? first : second;
            var crossing = (growsRight ? second : first).Legs[0].Cross;

            geometry.StrokeContains(pen, At(interrupted.Track, crossing)).Should().BeTrue();
            geometry.StrokeContains(pen, At(interrupted.Track, crossing + 2)).Should().BeFalse();
            geometry.StrokeContains(pen, At(interrupted.Track, crossing + 8)).Should().BeTrue();
            return Task.CompletedTask;

            Point At(double axis, double cross) => growsRight ? new(axis, cross) : new(cross, axis);
            Rect Bubble(double axis, double cross) => new(
                At(growsRight ? axis : 100 + gap - axis, cross - 15), growsRight ? new Size(100, 30) : new Size(30, 100));
        });
}
