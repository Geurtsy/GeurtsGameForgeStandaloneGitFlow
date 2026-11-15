// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Xml;
using System.Xml.Linq;

namespace GeurtsGameForge.GitFlow;

/// <summary>Parses fresh bounded structured reports; missing tests, external entities and inconsistent counts never pass.</summary>
public static class ValidationReports
{
    /// <summary>Returns explicit counters from supported TRX/NUnit formats and refuses unsupported or malformed evidence.</summary>
    public static (int Passed, int Failed, int Skipped) Parse(string path, string parser, bool requireTests)
    {
        RepositoryOperations.RejectLinks(path);
        if (!File.Exists(path) || new FileInfo(path).Length is 0 or > 4 * 1024 * 1024) throw new IOException("Required structured report is missing, empty or oversized.");
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4 * 1024 * 1024 });
        var root = XDocument.Load(reader).Root ?? throw new IOException("Report has no root.");
        var counters = parser switch
        {
            "trx" when root.Name.LocalName == "TestRun" => root.Descendants().SingleOrDefault(value => value.Name.LocalName == "Counters") ?? throw new IOException("TRX counters missing."),
            "nunit" when root.Name.LocalName == "test-run" => root,
            _ => throw new IOException("Report parser/root is unsupported.")
        };
        int Number(string name, bool required = false)
        {
            var text = counters.Attribute(name)?.Value;
            if (text is null && !required) return 0;
            if (!int.TryParse(text, out var number) || number < 0 || number > 10000000) throw new IOException("Invalid report count: " + name); return number;
        }
        var total = Number("total", true); var passed = Number("passed", true); var failed = Number("failed", true);
        var skipped = parser == "trx" ? Number("notExecuted") : Number("skipped") + Number("inconclusive");
        if (parser == "trx") failed += Number("error") + Number("timeout") + Number("aborted") + Number("notRunnable");
        if (passed + failed + skipped != total || requireTests && total == 0) throw new IOException("Zero tests or inconsistent structured report counts.");
        if (root.Descendants().Any(value => value.Name.LocalName == "Message" && (string?)value.Parent?.Attribute("level") == "Error")) failed++;
        return (passed, failed, skipped);
    }
}
