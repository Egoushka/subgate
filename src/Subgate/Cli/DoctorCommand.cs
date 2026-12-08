using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using Subgate.Config;

namespace Subgate.Cli;

/// <summary>
/// <c>subgate doctor [--config &lt;file&gt;]</c>: one markdown report to paste into an issue. It names the version, the platform,
/// which settings are set (never their values) and whether each check passes; every line is redacted before it is printed,
/// and nothing is sent anywhere. Exit 0 when every check passes, 1 when one fails.
/// </summary>
internal static class DoctorCommand
{
    private const int ExitUsage = 64;

    private sealed record Check(string Name, bool Ok, string Detail);

    public static int Run(string[] args, TextWriter output, TextWriter error, CliEnvironment environment)
    {
        string? configPath = null;
        switch (args)
        {
            case []:
                break;
            case ["--config", { Length: > 0 } path]:
                configPath = path;
                break;
            default:
                output.WriteLine("usage: subgate doctor [--config <file>]");
                return ExitUsage;
        }

        var home = environment.Variable("HOME");
        var lines = new List<string> { "## subgate doctor", string.Empty };
        lines.AddRange(ToolSection());
        lines.AddRange(PlatformSection());
        lines.AddRange(ConfigurationSection(environment, configPath));

        var checks = RunChecks(environment, configPath, error);
        lines.Add("### Checks");
        lines.Add(string.Empty);
        lines.AddRange(checks.Select(check => $"- {check.Name}: {(check.Ok ? "ok" : "FAIL")}, {check.Detail}"));

        foreach (var line in lines)
        {
            output.WriteLine(Redactor.Apply(line, home));
        }

        return checks.All(check => check.Ok) ? 0 : 1;
    }

    private static IEnumerable<string> ToolSection()
    {
        var informational = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var commit = informational is { } text && text.Split('+') is [_, { Length: > 0 } sha, ..] ? sha[..Math.Min(sha.Length, 12)] : "unknown";
        return
        [
            "### Tool",
            string.Empty,
            "- name: subgate",
            $"- version: {Program.Version}",
            $"- commit: {commit}",
            string.Empty,
        ];
    }

    private static IEnumerable<string> PlatformSection() =>
    [
        "### Platform",
        string.Empty,
        $"- os: {RuntimeInformation.OSDescription}",
        $"- arch: {RuntimeInformation.OSArchitecture}",
        $"- runtime: {RuntimeInformation.FrameworkDescription}",
        string.Empty,
    ];

    private static IEnumerable<string> ConfigurationSection(CliEnvironment environment, string? configPath)
    {
        yield return "### Configuration";
        yield return string.Empty;
        foreach (var name in new[]
        {
            CliEnvironment.UrlVariable, CliEnvironment.TokenVariable, CliEnvironment.ConsumerVariable,
            CliEnvironment.QueueDirectoryVariable, CliEnvironment.ClaudeVariable,
        })
        {
            yield return $"- {name}: {(environment.Variable(name) is { Length: > 0 } ? "set" : "not set")}";
        }

        yield return $"- --config: {(configPath is null ? "not given" : "given")}";
        yield return string.Empty;
    }

    private static List<Check> RunChecks(CliEnvironment environment, string? configPath, TextWriter error)
    {
        var checks = new List<Check>();

        checks.Add(environment.Url() is null
            ? new Check("client-url", false, $"{CliEnvironment.UrlVariable} is not an http or https address")
            : new Check("client-url", true, "an http or https address"));

        checks.Add(SqliteWorks());

        checks.Add(DirectoryWritable("queue-directory", environment.QueueDirectory()));

        if (environment.Variable(CliEnvironment.UrlVariable) is { Length: > 0 } && environment.Url() is not null)
        {
            // Only when the owner pointed the client at a service: a bare machine has none running, and that is not a fault.
            using var healthError = new StringWriter();
            var healthy = HealthcheckCommand.Run(healthError, environment).GetAwaiter().GetResult() == 0;
            checks.Add(new Check("service", healthy, healthy ? "healthz answered 200" : healthError.ToString().Trim()));
        }

        if (configPath is not null)
        {
            checks.Add(ConfigLoads(configPath, out var config));
            if (config is not null)
            {
                var stateDirectory = Path.GetDirectoryName(Path.GetFullPath(config.StatePath)) ?? ".";
                checks.Add(DirectoryWritable("state-directory", stateDirectory));
            }
        }

        return checks;
    }

    private static Check SqliteWorks()
    {
        try
        {
            using var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "select 1";
            return command.ExecuteScalar() is 1L
                ? new Check("sqlite", true, "the native library loads and answers")
                : new Check("sqlite", false, "an in-memory query returned an unexpected answer");
        }
        catch (Exception e)
        {
            return new Check("sqlite", false, $"the native library does not work ({e.GetType().Name})");
        }
    }

    private static Check ConfigLoads(string path, out SubgateConfig? config)
    {
        try
        {
            config = ConfigLoader.Load(path);
            return new Check("config", true, "parses and validates");
        }
        catch (ConfigException e)
        {
            config = null;
            return new Check("config", false, $"{e.Problems.Count} problem(s); `subgate serve --config <file>` prints them");
        }
    }

    /// <summary>Writable when the directory, or the nearest existing parent it would be created under, takes a new file.</summary>
    private static Check DirectoryWritable(string name, string directory)
    {
        var existing = Path.GetFullPath(directory);
        while (!Directory.Exists(existing))
        {
            if (File.Exists(existing) || Path.GetDirectoryName(existing) is not { } parent)
            {
                return new Check(name, false, "the path is not a directory and has no directory above it");
            }

            existing = parent;
        }

        var probe = Path.Combine(existing, $".subgate-doctor-{Guid.NewGuid():N}");
        try
        {
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return new Check(name, true, existing == Path.GetFullPath(directory) ? "writable" : "will be created, the parent is writable");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Check(name, false, $"not writable ({e.GetType().Name})");
        }
    }
}
