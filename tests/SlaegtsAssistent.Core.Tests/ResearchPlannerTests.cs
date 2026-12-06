using FluentAssertions;
using SlaegtsAssistent.Core.FamilyTrees;
using SlaegtsAssistent.Core.Gedcom;
using SlaegtsAssistent.Core.Research;

namespace SlaegtsAssistent.Core.Tests;

public sealed class ResearchPlannerTests
{
    [Fact]
    public void Forskningsmålet_ændrer_prioritering_af_samme_data()
    {
        WithTree("""
            0 HEAD
            0 @I1@ INDI
            1 NAME Jens /Jensen/
            1 BIRT
            2 DATE 1870
            1 FAMC @F1@
            0 @I2@ INDI
            1 NAME Jens /Jensen/
            1 BIRT
            2 DATE 1842
            2 PLAC Rye
            1 BIRT
            2 DATE 1846
            2 PLAC Rye
            0 @F1@ FAM
            1 HUSB @I2@
            1 CHIL @I1@
            0 TRLR
            """, create =>
        {
            var ancestors = create(ResearchGoal.Ancestors, []);
            var conflicts = create(ResearchGoal.Conflicts, []);
            ancestors[0].Kind.Should().Be(ResearchTaskKind.Parents);
            conflicts[0].Kind.Should().Be(ResearchTaskKind.Conflict);
            conflicts[0].PersonId.Should().Be("@I2@");
            conflicts[0].Evidence.Should().Contain(entry => entry.Contains("1842"))
                .And.Contain(entry => entry.Contains("1846"));
            ancestors.Select(task => task.PersonId).Should().Contain(["@I1@", "@I2@"]);
        });
    }

    [Fact]
    public void Tabt_kilde_og_negativt_opslag_afgrænses_til_sted_og_periode()
    {
        WithTree("""
            0 HEAD
            0 @I1@ INDI
            1 NAME Hans /Jensen/
            1 BIRT
            2 DATE 1842
            2 PLAC Rye
            0 TRLR
            """, create =>
        {
            ResearchAttempt Attempt(string person, string place, int from, int to, ResearchOutcome result) =>
                new(person, new(ResearchSourceKind.Baptism, place, new(from, to)), result, null, DateTimeOffset.UnixEpoch);

            var tasks = create(ResearchGoal.Ancestors,
                [
                    Attempt("@I2@", "Rye", 1842, 1844, ResearchOutcome.NoResult),
                    Attempt("@I1@", "Viby", 1842, 1844, ResearchOutcome.Lost),
                    Attempt("@I1@", "Rye", 1842, 1842, ResearchOutcome.NoResult),
                    Attempt("@I2@", "Rye", 1844, 1844, ResearchOutcome.Lost),
                ]);
            tasks[0].Sources.Where(source => source.Kind == ResearchSourceKind.Baptism)
                .Should().ContainSingle()
                .Which.Years.Should().Be(new ResearchYears(1843, 1843));
        });
    }

    private static void WithTree(string content,
        Action<Func<ResearchGoal, IReadOnlyList<ResearchAttempt>, IReadOnlyList<ResearchTask>>> assert)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, content);
            var tree = new GedcomLoader().Load(path);
            var index = new FamilyTreeIndex(tree);
            assert((goal, attempts) => ResearchPlanner.CreateTasks(tree, index, "@I1@", true, goal, attempts));
        }
        finally { File.Delete(path); }
    }
}
