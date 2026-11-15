// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

/// <summary>Separates content-bearing reads and explicit mutations from ordinary diagnostic output.</summary>
internal sealed record GitExecutionOptions(bool Mutation = false, bool SensitiveOutput = false,
    string? Input = null, bool Transfer = false, bool AllowTruncatedOutput = false,
    IReadOnlyDictionary<string, string>? Environment = null, string? ProgressPath = null, string? OperationIdentifier = null);
