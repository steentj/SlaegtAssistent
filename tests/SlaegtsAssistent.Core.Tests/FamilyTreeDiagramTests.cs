using FluentAssertions;
using SlaegtsAssistent.Core.FamilyTrees;

namespace SlaegtsAssistent.Core.Tests;

public sealed class FamilyTreeDiagramTests
{
    [Theory]
    [InlineData("3 FEB 1942", "03.02.1942")]
    [InlineData("09 NOV 98", "09.11.0098")]
    [InlineData("03.02.01942", "03.02.1942")]
    [InlineData("29 FEB 1900", "?")]
    [InlineData("FEB 1942", "?")]
    [InlineData("1942", "?")]
    [InlineData("ABT 3 FEB 1942", "?")]
    [InlineData("Ukendt", "?")]
    public void LevedatoerViserKunKompletteDatoer(string birth, string expected)
    {
        var node = new FamilyTreeDiagramNode(new("A", "Anna", birth, "", "23 DEC 2001", ""), 0);

        node.Label.Should().Be($"Anna ({expected} - 23.12.2001)");
    }
}
