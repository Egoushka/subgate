using Subgate.Cli;

namespace Subgate.Tests.Cli;

public class DoctorCommandTests
{
    private const string FakeToken = "tok_Zq7Hn2Vb9Xc4Lm8Rk1Wd5Ts3Yp6Gf0AaBbCc"; // gitleaks:allow (fake test value)
    private const string FakeGithubToken = "ghp_ABCDEFGHIJKLMNOPQRSTUVWX0123456789"; // gitleaks:allow (fake test value)
    private const string FakeUser = "planted-user";
    private const string FakePassword = "planted-pass-9d3f";

    [Fact]
    public async Task The_report_has_every_section_and_exits_zero_when_every_check_passes()
    {
        using var harness = new CliHarness();

        var result = await CliHarness.Run(harness.Environment("t", new OkHandler()), "doctor");

        Assert.Equal(0, result.ExitCode);
        foreach (var heading in new[] { "### Tool", "### Platform", "### Configuration", "### Checks" })
        {
            Assert.Contains(heading, result.Output);
        }

        Assert.Contains("- name: subgate", result.Output);
        Assert.Contains("- sqlite: ok", result.Output);
        Assert.Contains("- service: ok", result.Output);
        Assert.Contains($"- {CliEnvironment.TokenVariable}: set", result.Output);
        Assert.DoesNotContain("FAIL", result.Output);
    }

    [Fact]
    public async Task Settings_are_named_and_marked_set_or_not_set_without_a_value()
    {
        using var harness = new CliHarness();

        var result = await CliHarness.Run(harness.Environment(null, new OkHandler()), "doctor");

        Assert.Contains($"- {CliEnvironment.TokenVariable}: not set", result.Output);
        Assert.Contains($"- {CliEnvironment.UrlVariable}: set", result.Output);
        Assert.DoesNotContain("subgate.test", result.Output);
    }

    [Fact]
    public async Task Exits_one_and_says_which_check_failed_when_a_check_fails()
    {
        using var harness = new CliHarness();
        var environment = harness.Environment(null, new OkHandler(), extra: [(CliEnvironment.UrlVariable, "not a url")]);

        var result = await CliHarness.Run(environment, "doctor");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("- client-url: FAIL", result.Output);
    }

    [Fact]
    public async Task Exits_one_when_the_configured_service_does_not_answer()
    {
        using var harness = new CliHarness();

        var result = await CliHarness.Run(harness.Environment(null, new DownHandler()), "doctor");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("- service: FAIL", result.Output);
    }

    [Fact]
    public async Task Does_not_ask_for_a_service_when_none_is_configured()
    {
        using var harness = new CliHarness();
        var handler = new DownHandler();
        var variables = new Dictionary<string, string>
        {
            [CliEnvironment.QueueDirectoryVariable] = harness.QueueDirectory,
        };
        var environment = new CliEnvironment(
            name => variables.GetValueOrDefault(name), new StringReader(string.Empty), TimeProvider.System, handler);

        var result = await CliHarness.Run(environment, "doctor");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(0, handler.Requests);
        Assert.DoesNotContain("- service:", result.Output);
    }

    [Fact]
    public async Task A_config_that_does_not_validate_fails_the_check_without_printing_its_content()
    {
        using var harness = new CliHarness();
        var config = Path.Combine(harness.Directory, "bad.yaml");
        File.WriteAllText(config, $"listen: {FakeUser}:{FakePassword}\n");

        var result = await CliHarness.Run(harness.Environment(null, new OkHandler()), "doctor", "--config", config);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("- config: FAIL", result.Output);
        Assert.DoesNotContain(FakePassword, result.Output + result.Error);
    }

    [Fact]
    public async Task A_valid_config_passes_and_its_state_directory_is_checked()
    {
        using var harness = new CliHarness();
        var config = Path.Combine(harness.Directory, "ok.yaml");
        File.WriteAllText(config, string.Join('\n',
            $"state: {Path.Combine(harness.Directory, "state", "subgate.db")}",
            "owner: you",
            "signal:",
            "  token_sha256: \"9675365e1d2f82000357d924fd38e2c4355609b903fd478f618f3d62ce947efa\"",
            "consumers:",
            "  - name: you",
            "    share: 40",
            "    token_sha256: \"0e4b55e312f8fe4fc1fed47fe076a96f93fb784a80023683b7d8ad6d6a50cf1e\""));

        var result = await CliHarness.Run(harness.Environment(null, new OkHandler()), "doctor", "--config", config);

        Assert.Contains("- config: ok", result.Output);
        Assert.Contains("- state-directory: ok", result.Output);
    }

    [Fact]
    public async Task Planted_secrets_never_reach_the_output()
    {
        using var harness = new CliHarness();
        var home = Path.Combine(harness.Directory, "home-of-planted-user");
        var config = Path.Combine(harness.Directory, "secret.yaml");
        File.WriteAllText(config, $"listen: 100.96.7.7:8070\nowner: {FakeToken}\nsignal:\n  token_sha256: {FakeToken}\n");
        var environment = harness.Environment(
            FakeToken, new DownHandler(), consumer: FakeGithubToken,
            extra:
            [
                (CliEnvironment.UrlVariable, $"http://{FakeUser}:{FakePassword}@box.ts.net:8070"),
                (CliEnvironment.ClaudeVariable, $"{home}/bin/claude"),
                (CliEnvironment.QueueDirectoryVariable, Path.Combine(home, "queue")),
                ("HOME", home),
            ]);

        var result = await CliHarness.Run(environment, "doctor", "--config", config);

        Assert.Equal(1, result.ExitCode);
        var printed = result.Output + result.Error;
        foreach (var secret in new[] { FakeToken, FakeGithubToken, FakeUser, FakePassword, "100.96.7.7", "box.ts.net", home })
        {
            Assert.DoesNotContain(secret, printed);
        }
    }

    [Theory]
    [InlineData("see /home/me/.config/x", "/home/me", "see ~/.config/x")]
    [InlineData("http://user:pw@example.com/a", null, "http://<redacted>@example.com/a")]
    [InlineData("Authorization: Bearer abcdef", null, "Authorization: Bearer <redacted>")]
    [InlineData("reach 192.168.1.20 and 10.0.0.5 and 172.20.1.1", null, "reach <redacted> and <redacted> and <redacted>")]
    [InlineData("tailnet 100.100.0.9 100.127.1.1", null, "tailnet <redacted> <redacted>")]
    [InlineData("public 100.128.0.1 and 8.8.8.8", null, "public 100.128.0.1 and 8.8.8.8")]
    [InlineData("host nas.lab and box.tail1234.ts.net", null, "host <redacted> and <redacted>")]
    [InlineData("0123456789abcdef0123456789abcdef0123", null, "<redacted>")]
    [InlineData("/var/lib/subgate/queue-0123456789abcdef0123456789abcdef", null, "/var/lib/subgate/queue-0123456789abcdef0123456789abcdef")]
    public void The_redactor_removes_what_must_not_leave_the_machine(string input, string? home, string expected) =>
        Assert.Equal(expected, Redactor.Apply(input, home));

    [Fact]
    public async Task An_unknown_argument_prints_usage_and_exits_non_zero()
    {
        using var harness = new CliHarness();

        var result = await CliHarness.Run(harness.Environment(null, new OkHandler()), "doctor", "--nope");

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("usage: subgate doctor", result.Output);
    }

    private sealed class OkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
    }
}
