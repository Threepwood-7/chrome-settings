using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.Services;

public sealed class CommandLineService
{
    private static readonly HashSet<string> RiskySwitches =
    [
        "--ignore-certificate-errors",
        "--ignore-ssl-errors",
        "--safebrowsing-disable-download-protection",
        "--disable-component-update",
        "--disable-web-security",
        "--disable-features=siteperprocess",
        "--disable-site-isolation-trials"
    ];

    private static readonly SwitchSourceModuleDefinition[] SourceModules =
    [
        new("ash/constants"),
        new("base"),
        new("cc/base"),
        new("chrome/common"),
        new("components/metrics"),
        new("components/variations"),
        new("components/viz/common"),
        new("content/public/common"),
        new("extensions/common"),
        new("gpu/config"),
        new("media/base"),
        new("sandbox/policy"),
        new("services/network/public/cpp"),
        new("ui/gl")
    ];

    private static readonly Regex SwitchFileRegex = new(@"(^|/)([A-Za-z0-9_]+_)?switches\.(cc|h)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex NamespaceOpenRegex = new(@"\bnamespace\s+([A-Za-z_][A-Za-z0-9_]*)\s*\{", RegexOptions.Compiled);
    private static readonly Regex SwitchDefinitionRegex = new(@"\b(?<symbol>k[A-Za-z0-9_]+)\s*(?:\[\])?\s*=\s*\""(?<literal>[^\""\r\n]+)\""", RegexOptions.Compiled | RegexOptions.Singleline);
    private static readonly Regex ValidSwitchLiteralRegex = new(@"^(\?|[a-z0-9][a-z0-9._-]*)$", RegexOptions.Compiled);

    private readonly AppPathsService _paths;
    private HashSet<string> _knownSwitches = new(StringComparer.OrdinalIgnoreCase);
    private List<CommandLineSwitchCatalogEntry> _catalogEntries = [];

    public CommandLineService(AppPathsService paths)
    {
        _paths = paths;
        LoadSwitchSnapshot();
    }

    public IReadOnlyList<CommandLineSwitchCatalogEntry> GetCatalogEntries()
    {
        return _catalogEntries;
    }

    public string ReadCurrent(EnvironmentVariableTarget target)
    {
        return Environment.GetEnvironmentVariable("G_CHROME_CMDLINE_OPT", target) ?? string.Empty;
    }

    public (string Process, string User, string Machine) ReadDiagnostics()
    {
        return
        (
            Environment.GetEnvironmentVariable("G_CHROME_CMDLINE_OPT", EnvironmentVariableTarget.Process) ?? string.Empty,
            Environment.GetEnvironmentVariable("G_CHROME_CMDLINE_OPT", EnvironmentVariableTarget.User) ?? string.Empty,
            Environment.GetEnvironmentVariable("G_CHROME_CMDLINE_OPT", EnvironmentVariableTarget.Machine) ?? string.Empty
        );
    }

    public EnvOperation BuildUserOperation(string newValue)
    {
        var before = ReadCurrent(EnvironmentVariableTarget.User);
        return new EnvOperation
        {
            VariableName = "G_CHROME_CMDLINE_OPT",
            BeforeValue = string.IsNullOrEmpty(before) ? null : before,
            AfterValue = string.IsNullOrWhiteSpace(newValue) ? null : newValue,
            Target = EnvironmentVariableTarget.User
        };
    }

    public void ApplyOperation(EnvOperation operation)
    {
        Environment.SetEnvironmentVariable(operation.VariableName, operation.AfterValue, operation.Target);
        Environment.SetEnvironmentVariable(operation.VariableName, operation.AfterValue, EnvironmentVariableTarget.Process);
    }

    public CmdlineValidationResult Validate(string rawValue, bool deduplicate)
    {
        var errors = new List<string>();
        var tokens = Tokenize(rawValue, errors);

        if (deduplicate)
        {
            tokens = Deduplicate(tokens);
        }

        var unknown = new List<string>();
        var risky = new List<string>();

        foreach (var token in tokens)
        {
            if (!token.StartsWith("-", StringComparison.Ordinal))
            {
                continue;
            }

            var canonical = CanonicalizeSwitch(token);

            if (RiskySwitches.Contains(canonical))
            {
                risky.Add(canonical);
            }

            if (!_knownSwitches.Contains(canonical))
            {
                unknown.Add(canonical);
            }
        }

        var normalized = string.Join(" ", tokens.Select(QuoteIfNeeded));

        return new CmdlineValidationResult
        {
            Tokens = tokens,
            ParseErrors = errors,
            UnknownSwitches = unknown.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(),
            RiskySwitches = risky.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(),
            NormalizedValue = normalized
        };
    }

    public async Task RefreshSwitchSnapshotAsync(CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ChromeSettingsNet/1.0");

        var discoveredEntries = new List<CommandLineSwitchCatalogEntry>();

        foreach (var module in SourceModules)
        {
            var archiveUrl = BuildArchiveUrl(module.Path);
            await using var archiveStream = await client.GetStreamAsync(archiveUrl, cancellationToken);
            using var gzip = new GZipStream(archiveStream, CompressionMode.Decompress);
            using var tarReader = new TarReader(gzip);

            TarEntry? tarEntry;
            while ((tarEntry = tarReader.GetNextEntry()) is not null)
            {
                if (tarEntry.EntryType is not TarEntryType.RegularFile and not TarEntryType.V7RegularFile)
                {
                    continue;
                }

                var entryName = tarEntry.Name.Replace('\\', '/');
                if (!IsSwitchSourceFile(entryName) || tarEntry.DataStream is null)
                {
                    continue;
                }

                using var reader = new StreamReader(tarEntry.DataStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: false);
                var sourceText = await reader.ReadToEndAsync();
                var sourcePath = $"{module.Path}/{entryName}";
                discoveredEntries.AddRange(ParseSwitchEntries(sourceText, sourcePath));
            }
        }

        var catalogEntries = discoveredEntries
            .GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .Select(ChooseBestEntry)
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var payload = new CommandLineSwitchCatalog
        {
            GeneratedAtUtc = DateTime.UtcNow.ToString("u"),
            Source = "https://chromium.googlesource.com/chromium/src/+/HEAD",
            SourceModules = SourceModules
                .Select(module => new CommandLineSwitchSourceModule
                {
                    Path = module.Path,
                    ArchiveUrl = BuildArchiveUrl(module.Path)
                })
                .ToList(),
            Entries = catalogEntries,
            Switches = catalogEntries.Select(e => e.Name).ToList()
        };

        File.WriteAllText(_paths.SwitchCatalogPath, JsonSerializer.Serialize(payload, JsonDefaults.SerializerOptions));
        LoadSwitchSnapshot();
    }

    private void LoadSwitchSnapshot()
    {
        _catalogEntries = [];
        _knownSwitches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!File.Exists(_paths.SwitchCatalogPath))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(_paths.SwitchCatalogPath);
            var catalog = JsonSerializer.Deserialize<CommandLineSwitchCatalog>(json, JsonDefaults.SerializerOptions)
                          ?? new CommandLineSwitchCatalog();

            _catalogEntries = catalog.Entries
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Name))
                .GroupBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .Select(group => ChooseBestEntry(group))
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var entry in _catalogEntries)
            {
                _knownSwitches.Add(entry.Name);
            }

            foreach (var item in catalog.Switches)
            {
                if (!string.IsNullOrWhiteSpace(item))
                {
                    _knownSwitches.Add(item);
                }
            }
        }
        catch
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_paths.SwitchCatalogPath));
                if (!doc.RootElement.TryGetProperty("switches", out var switchesElement) || switchesElement.ValueKind != JsonValueKind.Array)
                {
                    return;
                }

                foreach (var item in switchesElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    var value = item.GetString();
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        continue;
                    }

                    _knownSwitches.Add(value);
                }
            }
            catch
            {
                // Ignore malformed snapshots and keep validation best-effort.
            }
        }
    }

    private static string BuildArchiveUrl(string path)
    {
        return $"https://chromium.googlesource.com/chromium/src/+archive/HEAD/{path}.tar.gz";
    }

    private static bool IsSwitchSourceFile(string entryName)
    {
        return SwitchFileRegex.IsMatch(entryName);
    }

    private static IEnumerable<CommandLineSwitchCatalogEntry> ParseSwitchEntries(string sourceText, string sourcePath)
    {
        var lines = sourceText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var pendingComments = new List<string>();
        var statementBuilder = new StringBuilder();
        string statementComment = string.Empty;
        var inStatement = false;
        var braceDepth = 0;
        var namespaceStack = new Stack<NamespaceFrame>();

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            var inSwitchesNamespace = namespaceStack.Any(frame => string.Equals(frame.Name, "switches", StringComparison.Ordinal));

            if (inSwitchesNamespace && trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                pendingComments.Add(trimmed[2..].Trim());
                UpdateNamespaceState(rawLine, namespaceStack, ref braceDepth);
                continue;
            }

            if (inSwitchesNamespace && inStatement)
            {
                statementBuilder.AppendLine(rawLine);
                if (trimmed.Contains(';'))
                {
                    foreach (var entry in ParseStatement(statementBuilder.ToString(), statementComment, sourcePath))
                    {
                        yield return entry;
                    }

                    statementBuilder.Clear();
                    statementComment = string.Empty;
                    inStatement = false;
                }

                UpdateNamespaceState(rawLine, namespaceStack, ref braceDepth);
                continue;
            }

            if (!inSwitchesNamespace || string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith('#') || trimmed.StartsWith("namespace ", StringComparison.Ordinal))
            {
                pendingComments.Clear();
                UpdateNamespaceState(rawLine, namespaceStack, ref braceDepth);
                continue;
            }

            if (LooksLikeSwitchDefinitionStart(trimmed))
            {
                statementComment = NormalizeComment(pendingComments);
                pendingComments.Clear();
                statementBuilder.Clear();
                statementBuilder.AppendLine(rawLine);

                if (trimmed.Contains(';'))
                {
                    foreach (var entry in ParseStatement(statementBuilder.ToString(), statementComment, sourcePath))
                    {
                        yield return entry;
                    }

                    statementBuilder.Clear();
                    statementComment = string.Empty;
                }
                else
                {
                    inStatement = true;
                }

                UpdateNamespaceState(rawLine, namespaceStack, ref braceDepth);
                continue;
            }

            pendingComments.Clear();
            UpdateNamespaceState(rawLine, namespaceStack, ref braceDepth);
        }
    }

    private static void UpdateNamespaceState(string rawLine, Stack<NamespaceFrame> namespaceStack, ref int braceDepth)
    {
        var line = rawLine;
        var namespaceMatches = NamespaceOpenRegex.Matches(line);
        var namespaceCountOnLine = 0;
        foreach (Match match in namespaceMatches)
        {
            namespaceCountOnLine += 1;
            namespaceStack.Push(new NamespaceFrame(match.Groups[1].Value, braceDepth + namespaceCountOnLine));
        }

        braceDepth += line.Count(ch => ch == '{');
        braceDepth -= line.Count(ch => ch == '}');

        while (namespaceStack.Count > 0 && braceDepth < namespaceStack.Peek().Depth)
        {
            namespaceStack.Pop();
        }
    }

    private static bool LooksLikeSwitchDefinitionStart(string line)
    {
        return line.Contains("k", StringComparison.Ordinal) &&
               line.Contains('=') &&
               (line.Contains("char", StringComparison.Ordinal) || line.Contains("string_view", StringComparison.Ordinal));
    }

    private static IEnumerable<CommandLineSwitchCatalogEntry> ParseStatement(string statement, string comment, string sourcePath)
    {
        if (ShouldSkipComment(comment))
        {
            yield break;
        }

        foreach (Match match in SwitchDefinitionRegex.Matches(statement))
        {
            if (!match.Success)
            {
                continue;
            }

            var literal = match.Groups["literal"].Value.Trim();
            if (!IsLikelySwitchLiteral(literal, comment, sourcePath))
            {
                continue;
            }

            yield return new CommandLineSwitchCatalogEntry
            {
                Name = "--" + literal,
                Description = comment,
                SourcePath = sourcePath,
                SourceUrl = $"https://chromium.googlesource.com/chromium/src/+/HEAD/{sourcePath}",
                IsTestOnly = sourcePath.Contains("/test/", StringComparison.OrdinalIgnoreCase) || sourcePath.Contains("test_switches", StringComparison.OrdinalIgnoreCase)
            };
        }
    }

    private static bool IsLikelySwitchLiteral(string literal, string comment, string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(literal) || literal.Contains(' ') || literal.Contains('/') || literal.Contains('\\'))
        {
            return false;
        }

        if (!ValidSwitchLiteralRegex.IsMatch(literal))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(comment) && comment.StartsWith(literal + ":", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(comment) && comment.Contains("can be passed to --", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (sourcePath.Contains("ui/gl/", StringComparison.OrdinalIgnoreCase) && !literal.Contains('-', StringComparison.Ordinal) && string.IsNullOrWhiteSpace(comment))
        {
            return false;
        }

        return true;
    }

    private static bool ShouldSkipComment(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return false;
        }

        return comment.Contains("possible values", StringComparison.OrdinalIgnoreCase) ||
               comment.Contains("values for", StringComparison.OrdinalIgnoreCase) ||
               comment.Contains("value for", StringComparison.OrdinalIgnoreCase) ||
               comment.Contains("the values the", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeComment(List<string> comments)
    {
        if (comments.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(" ", comments
            .Select(line => line.Trim())
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Where(line => line.Trim('-').Length > 0)
            .Where(line => !line.StartsWith("Can't find the switch", StringComparison.OrdinalIgnoreCase))
            .Where(line => !line.StartsWith("When commenting your switch", StringComparison.OrdinalIgnoreCase)));
    }

    private static CommandLineSwitchCatalogEntry ChooseBestEntry(IEnumerable<CommandLineSwitchCatalogEntry> entries)
    {
        return entries
            .OrderBy(entry => entry.IsTestOnly)
            .ThenByDescending(entry => entry.Description?.Length ?? 0)
            .ThenBy(entry => entry.SourcePath.EndsWith(".cc", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(entry => entry.SourcePath, StringComparer.OrdinalIgnoreCase)
            .First();
    }

    private static string CanonicalizeSwitch(string token)
    {
        var trimmed = token.Trim();
        var eq = trimmed.IndexOf('=');
        return eq < 0 ? trimmed : trimmed[..eq];
    }

    private static List<string> Deduplicate(List<string> tokens)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>(tokens.Count);

        foreach (var token in tokens)
        {
            if (!token.StartsWith("-", StringComparison.Ordinal))
            {
                result.Add(token);
                continue;
            }

            var key = CanonicalizeSwitch(token);
            if (seen.Add(key))
            {
                result.Add(token);
            }
        }

        return result;
    }

    public static List<string> Tokenize(string input, List<string>? parseErrors = null)
    {
        var tokens = new List<string>();
        if (string.IsNullOrWhiteSpace(input))
        {
            return tokens;
        }

        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < input.Length; i++)
        {
            var ch = input[i];

            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (char.IsWhiteSpace(ch) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        if (inQuotes)
        {
            parseErrors?.Add("Unbalanced quote detected.");
        }

        return tokens;
    }

    private static string QuoteIfNeeded(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return "\"\"";
        }

        if (!token.Contains(' ') && !token.Contains('"'))
        {
            return token;
        }

        return $"\"{token.Replace("\"", "\\\"")}\"";
    }

    private sealed record SwitchSourceModuleDefinition(string Path);

    private sealed record NamespaceFrame(string Name, int Depth);
}
