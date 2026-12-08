using FluentAssertions;
using SlaegtsAssistent.Core.FamilyTrees;
using SlaegtsAssistent.Core.Gedcom;
using System.Text;

namespace SlaegtsAssistent.Core.Tests;

public sealed class FamilyTreeDiagramTests
{
    [Fact]
    public void EfterkommernumreFølgerFødselsrækkefølgenOgErEnsIVisningOgEksport()
    {
        var dates = new[] { "1902", "1901", "", "MAR 1903", "2 APR 1903", "ABT 1904", "1905", "1906", "1907", "1908", "", "1902" };
        var gedcom = new StringBuilder("0 HEAD\n0 @I0@ INDI\n1 NAME Proband\n");
        for (var index = 0; index < dates.Length; index++)
        {
            gedcom.AppendLine($"0 @I{index + 1}@ INDI\n1 NAME Barn {index + 1}");
            if (dates[index].Length > 0) gedcom.AppendLine($"1 BIRT\n2 DATE {dates[index]}");
        }
        gedcom.AppendLine("0 @I13@ INDI\n1 NAME Barnebarn\n0 @F1@ FAM\n1 HUSB @I0@");
        foreach (var child in new[] { 11, 12, 1, 10, 6, 5, 9, 7, 8, 4, 2, 3 })
            gedcom.AppendLine($"1 CHIL @I{child}@");
        gedcom.AppendLine("0 @F2@ FAM\n1 WIFE @I12@\n1 CHIL @I13@\n0 TRLR");
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".ged");
        try
        {
            File.WriteAllText(path, gedcom.ToString());
            var index = new FamilyTreeIndex(new GedcomLoader().Load(path));
            var collapsed = FamilyTreeDiagram.Build(index, "@I0@", new HashSet<string> { "" });
            var secondChild = collapsed.Nodes.Single(node => node.DescendantNumber == "1.2");
            var diagram = FamilyTreeDiagram.Build(index, "@I0@", new HashSet<string> { "", secondChild.Key },
                FamilyTreeDirection.Descendants);
            diagram.Nodes.Where(node => node.Generation == 1).Select(node => node.Person.Id)
                .Should().Equal("@I2@", "@I12@", "@I1@", "@I4@", "@I5@", "@I6@", "@I7@", "@I8@", "@I9@", "@I10@", "@I11@", "@I3@");
            diagram.Nodes.Single(node => node.Person.Id == "@I10@").Label.Should().StartWith("1.(10) ");
            diagram.Nodes.Single(node => node.Person.Id == "@I13@").DescendantNumber.Should().Be("1.2.1");
            var plan = new FamilyTreeExportPlanner(index).Create("@I0@", "1", 0, 2);
            plan.Rows.SelectMany(row => row.Cells).Select(cell => (cell.Person!.Id, cell.DescendantNumber))
                .Should().Equal(diagram.Nodes.Select(node => (node.Person.Id, node.DescendantNumber)));
            plan.Rows[1].Cells[9].Format(FamilyTreeExportLayout.Compact)[0].Should().StartWith("#1.(10) ");
        }
        finally { File.Delete(path); }
    }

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
