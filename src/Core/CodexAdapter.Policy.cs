// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Audits effective executable extensions and exposes only the official deliberate Windows setup path.</summary>
public sealed partial class CodexAdapter
{
    /// <summary>Checks configuration and inventories before a thread can start; no raw configuration or secret-bearing layer is retained.</summary>
    internal async Task<string> AuditExtensionsAsync(AppServerTransport transport, string workspace, CancellationToken cancellationToken)
    {
        var response = await transport.RequestAsync("config/read", new { cwd = workspace, includeLayers = true }, cancellationToken);
        var config = response.GetProperty("config");
        if (Text(config, "approvals_reviewer") is { } reviewer && reviewer != "user") throw new IOException("Effective automatic reviewer is unsupported.");
        if (Text(config, "web_search") is { } web && web != "disabled") throw new IOException("Effective web search is not disabled.");
        var safe = new StringBuilder("reviewer=user; web=disabled;");
        var childFeatures = new HashSet<string>();
        if (response.TryGetProperty("layers", out var layers) && layers.ValueKind == JsonValueKind.Array)
        foreach (var layer in layers.EnumerateArray())
        {
            if (layer.TryGetProperty("disabledReason", out var disabled) && disabled.ValueKind == JsonValueKind.String) continue;
            var values = layer.GetProperty("config");
            foreach (var property in new[] { "mcp_servers", "hooks", "startup_commands", "agents" })
                if (values.TryGetProperty(property, out var extension) && extension.ValueKind is not JsonValueKind.Null && extension.GetRawText() is not ("{}" or "[]")) throw new IOException("Executable configuration requires review: " + property);
            if (layer.TryGetProperty("name", out var layerName) && Text(layerName, "type") == "sessionFlags" && values.TryGetProperty("features", out var features))
            foreach (var name in DisabledFeatures)
                if (features.TryGetProperty(name, out var enabled) && enabled.ValueKind == JsonValueKind.False) childFeatures.Add(name);
            if (layer.TryGetProperty("name", out var source)) safe.Append(Hash(Encoding.UTF8.GetBytes(source.GetRawText()))).Append(';');
        }
        if (DisabledFeatures.Any(name => !childFeatures.Contains(name))) throw new IOException("The effective child configuration does not confirm every required extension disable flag.");
        var requirements = await transport.RequestAsync("configRequirements/read", new { }, cancellationToken);
        if (requirements.TryGetProperty("requirements", out var rules) && rules.ValueKind != JsonValueKind.Null)
        {
            // Managed policy is not silently overridden. Requalification must establish compatibility first.
            foreach (var property in rules.EnumerateObject())
                if (property.Value.ValueKind != JsonValueKind.Null && property.Name is not ("allowedApprovalPolicies" or "allowedSandboxModes" or "allowedWebSearchModes" or "allowedWindowsSandboxImplementations")) throw new IOException("Managed requirement needs explicit compatibility verification: " + property.Name);
        }
        var skills = await transport.RequestAsync("skills/list", new { cwds = new[] { workspace }, forceReload = true }, cancellationToken);
        foreach (var entry in skills.GetProperty("data").EnumerateArray())
        {
            if (entry.TryGetProperty("errors", out var errors) && errors.GetArrayLength() > 0) throw new IOException("Skill discovery failed; effective extensions are unknown.");
            foreach (var skill in entry.GetProperty("skills").EnumerateArray())
                if (!skill.TryGetProperty("enabled", out var enabled) || enabled.GetBoolean()) throw new IOException("An enabled skill is outside the initial approved tool surface; disable it in the dedicated profile before verification.");
        }
        var plugins = await transport.RequestAsync("plugin/installed", new { }, cancellationToken);
        if (plugins.TryGetProperty("marketplaceLoadErrors", out var loadErrors) && loadErrors.GetArrayLength() > 0) throw new IOException("Installed plugin inventory is unavailable.");
        foreach (var marketplace in plugins.GetProperty("marketplaces").EnumerateArray())
            if (marketplace.TryGetProperty("plugins", out var entries) && entries.GetArrayLength() > 0) throw new IOException("Dedicated profile contains installed plugins; execution is blocked pending removal/review.");
        string? cursor = null; var cursors = new HashSet<string>();
        do
        {
            var servers = await transport.RequestAsync("mcpServerStatus/list", new { cursor, limit = 100 }, cancellationToken);
            if (servers.GetProperty("data").GetArrayLength() > 0) throw new IOException("External MCP servers are outside the approved initial execution surface.");
            cursor = Text(servers, "nextCursor");
            if (cursor is not null && !cursors.Add(cursor)) throw new IOException("MCP inventory cursor repeated.");
        } while (cursor is not null);
        return Hash(Encoding.UTF8.GetBytes(safe.ToString()));
    }

    /// <summary>Checks current MXC support; the compatibility confirmation parameter never enables administrator setup or a legacy fallback.</summary>
    public async Task<string> SetupSandboxAsync(CodexSettings settings, bool confirmedAdministrativeEffects, CancellationToken cancellationToken = default)
    {
        using var profile = await OwnProfileAsync(cancellationToken);
        await using var transport = await OpenAsync(settings, cancellationToken);
        var current = await transport.RequestAsync("windowsSandbox/readiness", new { }, cancellationToken);
        if (Text(current, "status") == "ready") return "Sandbox already reports ready; run native verification separately. No setup requested.";
        throw new IOException("MXC sandbox is unavailable (" + Text(current, "status") + "). Use a compatible Windows host; legacy elevated setup cannot qualify this pinned policy. No UAC, Windows feature change or fallback was requested.");
    }
}
