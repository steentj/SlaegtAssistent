namespace GedcomChecker.Core;

internal sealed record StandardReference(string Edition, string Pages, string Section, string? TagPath, bool Related);

internal static class StandardReferences
{
    internal static StandardReference? For(GedcomVersion version, string key, Node? node)
    {
        var modern = version == GedcomVersion.V70;
        var original = version == GedcomVersion.V55;
        var (pages, section) = key switch
        {
            "SYN-001" => modern ? ("9, 11–12", "§ 1.1, § 1.3 / Line")
                : (original ? "11–13" : "11–14", "gedcom_line"),
            "SYN-002.Level" or "SYN-002.Jump" => modern ? ("11–12", "§ 1.3 / Level")
                : (original ? "14" : "14–15", "level"),
            "SYN-003.Xref" => modern ? ("11–12", "§ 1.3 / Xref")
                : (original ? "10, 16" : "11, 17", "xref_ID"),
            "SYN-003.Duplicate" => modern ? ("12", "§ 1.3 / Xref")
                : (original ? "10" : "11", "xref_ID"),
            "SYN-003.Missing" => Record(version, node?.Tag),
            "SYN-003.Length" => (original ? "10" : "11", "gedcom_line"),
            "SYN-004.Head" or "SYN-004.Trailer" or "SYN-004.Repeated" => modern
                ? ("15", "§ 1.4 / HEAD, TRLR") : ("23", "LINEAGE_LINKED_GEDCOM"),
            "SYN-005.Missing" or "SYN-005.Version" => modern ? ("37, 94", "HEADER / GEDC, VERS")
                : ("23", "HEADER"),
            "SYN-006.Context" when modern && node?.Tag == "CONC" => ("14", "§ 1.3 / CONT"),
            "SYN-006.Context" when node?.Parent is null => modern
                ? ("36–37", "§ 3.2.1 / Dataset, RECORD") : ("23–24", "LINEAGE_LINKED_GEDCOM / RECORD"),
            "SYN-006.Context" => Record(version, node?.Record.Tag),
            "SYN-007" => modern ? ("14", "§ 1.3 / CONT")
                : ("10", "CONT, CONC"),
            "SYN-008" => modern ? ("25–26", "§ 2.4 / DateValue")
                : (original ? "40–42" : "45–48", "DATE_VALUE, DAY"),
            "SYN-009" => Domain(version, node),
            "SYN-010.Mismatch" => modern ? ("9, 37", "§ 1.1 / UTF-8, HEADER")
                : (original ? "23, 63–64" : "23, 77–79", "HEADER / CHAR"),
            "SYN-011.Expected" or "SEM-001.Type" => Record(version, node?.Record.Tag),
            "SYN-011.Forbidden" => modern ? ("13, 35", "§ 1.3 / LineVal, § 3.1")
                : (original ? "14–15" : "15–16", "line_value, pointer"),
            "SEM-001.Missing" => modern ? ("13", "§ 1.3 / Xref, voidPtr")
                : (original ? "15" : "16", "pointer"),
            "SEM-002.Family" when modern => ("39", "FAMILY_RECORD / CHIL, HUSB, WIFE"),
            "SEM-002.Person" when modern => node?.Tag == "FAMC"
                ? ("75", "g7:INDI-FAMC") : ("76", "g7:FAMS"),
            "SEM-002.Person" when !original => ("87–88", "FAMC, FAMS"),
            "SEM-002.Person" => ("25", "INDIVIDUAL_RECORD / FAMC, FAMS"),
            "SEM-002.Family" => ("24–25", "FAM_RECORD, INDIVIDUAL_RECORD"),
            "SEM-003" when modern => ("39, 41", "FAMILY_RECORD, INDIVIDUAL_RECORD"),
            _ => (null, null)
        };
        if (pages is null || section is null)
            return null;

        var path = key is "SYN-006.Context" or "SYN-009" or "SYN-011.Expected" or "SEM-001.Type"
            ? TagPath(node)
            : null;
        var related = key == "SEM-003" || key == "SEM-002.Family" && !modern;
        return new StandardReference(modern ? "7.0.18" : GedcomVersions.Name(version), pages, section, path, related);
    }

    private static (string Pages, string Section) Record(GedcomVersion version, string? tag) =>
        (tag, version) switch
        {
            ("HEAD", GedcomVersion.V70) => ("37–38", "HEADER"),
            ("HEAD", _) => ("23", "HEADER"),
            ("FAM", GedcomVersion.V70) => ("38–39, 48–51", "FAMILY_RECORD"),
            ("FAM", GedcomVersion.V55) => ("24–25, 30–31", "FAM_RECORD"),
            ("FAM", _) => ("24–25, 33–34", "FAM_RECORD"),
            ("INDI", GedcomVersion.V70) => ("40–41, 50–55", "INDIVIDUAL_RECORD"),
            ("INDI", GedcomVersion.V55) => ("25–26, 30–32", "INDIVIDUAL_RECORD"),
            ("INDI", _) => ("25–26, 34–36", "INDIVIDUAL_RECORD"),
            ("OBJE", GedcomVersion.V70) => ("41–42", "MULTIMEDIA_RECORD"),
            ("REPO", GedcomVersion.V70) => ("42", "REPOSITORY_RECORD"),
            ("SNOTE", GedcomVersion.V70) => ("42–43", "SHARED_NOTE_RECORD"),
            ("SOUR", GedcomVersion.V70) => ("44", "SOURCE_RECORD"),
            ("SUBM", GedcomVersion.V70) => ("45", "SUBMITTER_RECORD"),
            ("NOTE", GedcomVersion.V55) => ("26–27", "NOTE_RECORD"),
            ("OBJE", GedcomVersion.V55) => ("26", "MULTIMEDIA_RECORD"),
            ("REPO", GedcomVersion.V55) => ("27", "REPOSITORY_RECORD"),
            ("SOUR", GedcomVersion.V55) => ("27–28", "SOURCE_RECORD"),
            ("SUBM", GedcomVersion.V55) => ("28", "SUBMITTER_RECORD"),
            ("SUBN", GedcomVersion.V55) => ("28", "SUBMISSION_RECORD"),
            ("NOTE", _) => ("27", "NOTE_RECORD"),
            ("OBJE", _) => ("26–27", "MULTIMEDIA_RECORD"),
            ("REPO", _) => ("27", "REPOSITORY_RECORD"),
            ("SOUR", _) => ("27–28", "SOURCE_RECORD"),
            ("SUBM", _) => ("28–29", "SUBMITTER_RECORD"),
            ("SUBN", _) => ("28", "SUBMISSION_RECORD"),
            (_, GedcomVersion.V70) => ("34–37", "§ 3.1, § 3.2.1"),
            (_, GedcomVersion.V55) => ("23–36", "RECORD"),
            _ => ("23–40", "RECORD")
        };

    private static (string Pages, string Section) Domain(GedcomVersion version, Node? node) =>
        (node?.Tag, version) switch
        {
            ("ADOP", GedcomVersion.V70) => ("67", "g7:FAMC-ADOP"),
            ("EVEN", GedcomVersion.V70) when node?.Parent?.Tag is "DATA" or "SOUR" =>
                ("74", "g7:DATA-EVEN, g7:SOUR-EVEN"),
            ("NO", GedcomVersion.V70) => ("82", "g7:NO"),
            ("QUAY", GedcomVersion.V70) => ("85", "g7:QUAY"),
            ("ROLE", GedcomVersion.V70) => ("87", "g7:ROLE"),
            ("TYPE", GedcomVersion.V70) => ("93", "g7:NAME-TYPE"),
            ("MEDI", GedcomVersion.V70) => ("80", "g7:MEDI"),
            ("PEDI", GedcomVersion.V70) => ("83", "g7:PEDI"),
            ("RESN", GedcomVersion.V70) => ("86", "g7:RESN"),
            ("SEX", GedcomVersion.V70) => ("88", "g7:SEX"),
            ("STAT", GedcomVersion.V70) => ("89", "g7:FAMC-STAT, g7:ord-STAT"),
            (_, GedcomVersion.V70) => node?.Record.Tag == "FAM"
                ? ("48–50", "FAMILY_EVENT_STRUCTURE")
                : ("52–54", "INDIVIDUAL_EVENT_STRUCTURE"),
            ("ADOP", GedcomVersion.V55) => ("37", "ADOPTED_BY_WHICH_PARENT"),
            ("ADOP", _) => ("42", "ADOPTED_BY_WHICH_PARENT"),
            ("FORM", GedcomVersion.V55) => ("44", "GEDCOM_FORM"),
            ("FORM", _) => ("50", "GEDCOM_FORM"),
            ("MEDI", GedcomVersion.V55) => ("53", "SOURCE_MEDIA_TYPE"),
            ("MEDI", _) => ("62", "SOURCE_MEDIA_TYPE"),
            ("ORDI", GedcomVersion.V55) => ("50", "ORDINANCE_PROCESS_FLAG"),
            ("ORDI", _) => ("57", "ORDINANCE_PROCESS_FLAG"),
            ("PEDI", GedcomVersion.V55) => ("50", "PEDIGREE_LINKAGE_TYPE"),
            ("PEDI", _) => ("57", "PEDIGREE_LINKAGE_TYPE"),
            ("QUAY", GedcomVersion.V55) => ("38", "CERTAINTY_ASSESSMENT"),
            ("QUAY", _) => ("43", "CERTAINTY_ASSESSMENT"),
            ("RESN", GedcomVersion.V55) => ("52", "RESTRICTION_NOTICE"),
            ("RESN", _) => ("60", "RESTRICTION_NOTICE"),
            ("SEX", GedcomVersion.V55) => ("53", "SEX_VALUE"),
            ("SEX", _) => ("61", "SEX_VALUE"),
            ("STAT", _) => ("44", "CHILD_LINKAGE_STATUS"),
            _ => Record(version, node?.Record.Tag)
        };

    private static string TagPath(Node? node)
    {
        var tags = new Stack<string>();
        for (var current = node; current is not null; current = current.Parent)
            tags.Push(current.Tag);
        return string.Join(" → ", tags);
    }
}
