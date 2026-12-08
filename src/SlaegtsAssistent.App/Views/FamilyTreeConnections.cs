using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using SlaegtsAssistent.Core.FamilyTrees;

namespace SlaegtsAssistent.App.Views;

internal sealed class FamilyTreeConnections
{
    private const double TrackSpacing = 24;
    private const double CrossingGap = 3;
    internal const double MinimumGap = 64;
    private readonly Dictionary<int, Group[]> _corridors;
    private readonly int[] _directPartners;
    internal bool NeedsPartnerSpace { get; }

    internal FamilyTreeConnections(FamilyTreeDiagram diagram, bool horizontalAxis)
    {
        var ancestors = diagram.Edges.Where(edge => diagram.Nodes[edge.Parent].Generation < 0)
            .GroupBy(edge => edge.Child)
            .Select(edges => new { Child = edges.Key, Parents = edges.Select(edge => edge.Parent).Order().ToArray() })
            .GroupBy(family => (Column: InnerColumn(family.Child), Parents: string.Join(",", family.Parents)))
            .Select(families => new Group(families.Key.Column, -1,
                families.Select(family => family.Child).ToArray(), families.First().Parents));
        var descendants = diagram.Edges.Where(edge => diagram.Nodes[edge.Parent].Generation >= 0)
            .GroupBy(edge => edge.Parent)
            .Select(edges => new Group(InnerColumn(edges.Key), 1, [edges.Key], edges.Select(edge => edge.Child).ToArray()));

        var groups = ancestors.Concat(descendants).ToList();
        var partners = Enumerable.Range(0, diagram.Nodes.Count).Where(node => diagram.Nodes[node].IsPartner).ToArray();
        _directPartners = partners.Take(2).ToArray();
        if (partners.Length > 2)
        {
            groups.Add(new Group(0, -1, [0, .. partners.Skip(2)], []));
            NeedsPartnerSpace = !diagram.Nodes.Any(node => node.Generation < 0);
        }

        _corridors = groups
            .GroupBy(group => Math.Min(group.InnerColumn, group.OuterColumn(horizontalAxis)))
            .ToDictionary(corridor => corridor.Key, corridor => corridor.ToArray());

        int InnerColumn(int node) => Column(diagram.Nodes[node].Generation, horizontalAxis);
    }

    internal static int Column(int generation, bool horizontalAxis) => horizontalAxis ? -generation : generation;

    internal double Gap(int lowerColumn) => Math.Max(MinimumGap, (_corridors[lowerColumn].Length + 1) * TrackSpacing);

    internal IReadOnlyList<Route> RouteCorridor(int column, double near, double far, bool horizontalAxis, IReadOnlyList<Rect> bounds)
    {
        var groups = _corridors[column];
        var usedPorts = new List<double>();
        var routes = new List<Route>(groups.Length);
        for (var index = 0; index < groups.Length; index++)
        {
            var group = groups[index];
            var track = near + (far - near) * (index + 1) / (groups.Length + 1);
            var legs = new List<Leg>();
            var outerAfterInner = group.OuterColumn(horizontalAxis) > group.InnerColumn;
            AddLegs(group.Inner, outerAfterInner);
            AddLegs(group.Outer, !outerAfterInner);
            routes.Add(new(track, legs));

            void AddLegs(IEnumerable<int> nodes, bool useFarEdge)
            {
                foreach (var node in nodes)
                {
                    var rect = bounds[node];
                    var axis = horizontalAxis ? (useFarEdge ? rect.Right : rect.Left) : (useFarEdge ? rect.Bottom : rect.Top);
                    var center = horizontalAxis ? rect.Center.Y : rect.Center.X;
                    var halfBreadth = (horizontalAxis ? rect.Height : rect.Width) / 2;
                    var cross = center;
                    for (var offset = 0.0; offset <= halfBreadth - 5; offset += 6)
                    {
                        if (usedPorts.All(port => Math.Abs(port - (center - offset)) >= 5))
                        {
                            cross = center - offset;
                            break;
                        }
                        if (usedPorts.All(port => Math.Abs(port - (center + offset)) >= 5))
                        {
                            cross = center + offset;
                            break;
                        }
                    }
                    usedPorts.Add(cross);
                    legs.Add(new(node, axis, cross));
                }
            }
        }
        return routes;
    }

    internal StreamGeometry Draw(IReadOnlyDictionary<int, double> positions, IReadOnlyDictionary<int, double> thicknesses,
        IReadOnlyList<Rect> bounds, bool horizontalAxis, Vector translation)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();

        foreach (var partner in _directPartners)
        {
            var root = bounds[0];
            var other = bounds[partner];
            if (horizontalAxis)
                DrawTrack(root.Center.X, Math.Min(root.Bottom, other.Bottom), Math.Max(root.Top, other.Top));
            else
                DrawTrack(root.Center.Y, Math.Min(root.Right, other.Right), Math.Max(root.Left, other.Left));
        }

        foreach (var column in _corridors.Keys)
        {
            var near = positions.TryGetValue(column, out var lower)
                ? lower + thicknesses[column] / 2 : positions[0] - thicknesses[0] / 2 - MinimumGap;
            var far = positions.TryGetValue(column + 1, out var upper)
                ? upper - thicknesses[column + 1] / 2 : positions[0] + thicknesses[0] / 2 + MinimumGap;
            var routes = RouteCorridor(column, near, far, horizontalAxis, bounds);
            foreach (var route in routes)
            {
                var crossings = routes.Where(other => other != route)
                    .SelectMany(other => other.Legs.Where(leg => Between(route.Track, leg.Axis, other.Track)))
                    .Select(leg => leg.Cross).Order().ToArray();
                var min = route.Legs.Min(leg => leg.Cross);
                var max = route.Legs.Max(leg => leg.Cross);
                var center = (min + max) / 2;
                var attachments = new List<double>(route.Legs.Count);
                foreach (var leg in route.Legs)
                {
                    var clearance = crossings.Select(crossing => Math.Abs(crossing - leg.Cross) - CrossingGap - 1)
                        .DefaultIfEmpty(6).Min();
                    var radius = Math.Min(Math.Max(0, clearance), Math.Min(6, Math.Abs(center - leg.Cross)));
                    var direction = Math.Sign(route.Track - leg.Axis);
                    var attachment = leg.Cross + Math.Sign(center - leg.Cross) * radius;
                    context.BeginFigure(At(leg.Axis, leg.Cross), isFilled: false);
                    context.LineTo(At(route.Track - direction * radius, leg.Cross));
                    if (radius > 0) context.QuadraticBezierTo(At(route.Track, leg.Cross), At(route.Track, attachment));
                    context.EndFigure(isClosed: false);
                    attachments.Add(attachment);
                }

                // Et lille ophold markerer et kryds med en anden gren uden et forbindelsespunkt.
                var start = attachments.Min();
                var end = attachments.Max();
                foreach (var crossing in crossings)
                {
                    if (crossing + CrossingGap <= start || crossing - CrossingGap >= end) continue;
                    DrawTrack(route.Track, start, crossing - CrossingGap);
                    start = crossing + CrossingGap;
                }
                DrawTrack(route.Track, start, end);
            }
        }
        return geometry;

        Point At(double axis, double cross) => (horizontalAxis ? new Point(axis, cross) : new Point(cross, axis)) + translation;

        void DrawTrack(double track, double start, double end)
        {
            if (start >= end) return;
            context.BeginFigure(At(track, start), isFilled: false);
            context.LineTo(At(track, end));
            context.EndFigure(isClosed: false);
        }
    }

    private static bool Between(double value, double first, double second) =>
        value > Math.Min(first, second) && value < Math.Max(first, second);

    private sealed record Group(int InnerColumn, int Direction, int[] Inner, int[] Outer)
    {
        public int OuterColumn(bool horizontalAxis) => InnerColumn + Column(Direction, horizontalAxis);
    }

    internal sealed record Route(double Track, IReadOnlyList<Leg> Legs);
    internal readonly record struct Leg(int Node, double Axis, double Cross);
}
