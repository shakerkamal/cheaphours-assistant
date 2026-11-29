using CheapHours.Assistant.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>The settings are checked at startup; every failure names the setting and never shows a key.</summary>
public sealed class CheapHoursApiOptionsTests
{
    private readonly string _readKey = "read-" + Guid.NewGuid().ToString("N");
    private readonly string _executeKey = "execute-" + Guid.NewGuid().ToString("N");

    [Fact]
    public void Complete_settings_pass()
    {
        Assert.True(Validate(Valid()).Succeeded);
    }

    [Fact]
    public void A_missing_base_url_is_named()
    {
        var options = Valid();
        options.BaseUrl = null;

        AssertFailsNaming(options, CheapHoursApiOptions.BaseUrlSetting);
    }

    [Fact]
    public void A_missing_read_key_is_named()
    {
        var options = Valid();
        options.ReadApiKey = null;

        AssertFailsNaming(options, CheapHoursApiOptions.ReadApiKeySetting);
    }

    [Fact]
    public void The_execute_key_is_optional()
    {
        var options = Valid();
        options.ExecuteApiKey = null;

        Assert.True(Validate(options).Succeeded);
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("has\u0007bell")]
    public void A_key_that_cannot_be_sent_in_a_header_is_named(string key)
    {
        var read = Valid();
        read.ReadApiKey = key;
        var execute = Valid();
        execute.ExecuteApiKey = key;

        AssertFailsNaming(read, CheapHoursApiOptions.ReadApiKeySetting);
        AssertFailsNaming(execute, CheapHoursApiOptions.ExecuteApiKeySetting);
    }

    [Fact]
    public void Plain_http_to_a_remote_host_is_refused()
    {
        var options = Valid();
        options.BaseUrl = new Uri("http://api.example.test");

        var failure = AssertFailsNaming(options, CheapHoursApiOptions.BaseUrlSetting);
        Assert.Contains("https is required off loopback", failure, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://localhost:5080")]
    [InlineData("http://127.0.0.1:5080/")]
    [InlineData("http://[::1]:5080/")]
    [InlineData("https://api.example.test")]
    [InlineData("https://api.example.test/cheaphours/")]
    public void Https_or_loopback_http_is_allowed(string url)
    {
        var options = Valid();
        options.BaseUrl = new Uri(url);

        var result = Validate(options);
        Assert.True(result.Succeeded, result.FailureMessage);
    }

    [Theory]
    [InlineData("v1/")]
    [InlineData("ftp://api.example.test")]
    [InlineData("https://user:secret@api.example.test")]
    [InlineData("https://api.example.test/?key=1")]
    public void Other_base_urls_are_refused(string url)
    {
        var options = Valid();
        options.BaseUrl = new Uri(url, UriKind.RelativeOrAbsolute);

        var failure = AssertFailsNaming(options, CheapHoursApiOptions.BaseUrlSetting);
        Assert.DoesNotContain("secret", failure, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(0)]
    [InlineData(61)]
    public void A_timeout_outside_1_to_60_seconds_is_refused(double seconds)
    {
        var options = Valid();
        options.Timeout = TimeSpan.FromSeconds(seconds);

        AssertFailsNaming(options, CheapHoursApiOptions.TimeoutSetting);
    }

    [Fact]
    public void The_timeout_defaults_to_10_seconds() => Assert.Equal(TimeSpan.FromSeconds(10), new CheapHoursApiOptions().Timeout);

    [Fact]
    public void No_failure_message_or_string_form_contains_a_key()
    {
        var options = Valid();
        options.BaseUrl = new Uri("http://api.example.test");
        options.Timeout = TimeSpan.Zero;

        var result = Validate(options);

        Assert.True(result.Failed);
        Assert.DoesNotContain(_readKey, result.FailureMessage, StringComparison.Ordinal);
        Assert.DoesNotContain(_executeKey, result.FailureMessage, StringComparison.Ordinal);
        Assert.DoesNotContain(_readKey, options.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(_executeKey, options.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_registration_binds_the_section_and_validates_it()
    {
        using var provider = Register(new Dictionary<string, string?>
        {
            [CheapHoursApiOptions.BaseUrlSetting] = "https://api.example.test",
            [CheapHoursApiOptions.ReadApiKeySetting] = _readKey,
            [CheapHoursApiOptions.TimeoutSetting] = "00:00:05",
        });

        var options = provider.GetRequiredService<IOptions<CheapHoursApiOptions>>().Value;

        Assert.Equal(new Uri("https://api.example.test"), options.BaseUrl);
        Assert.Equal(TimeSpan.FromSeconds(5), options.Timeout);
        Assert.Null(options.ExecuteApiKey);
    }

    [Fact]
    public void A_client_is_never_built_from_invalid_settings()
    {
        using var provider = Register(new Dictionary<string, string?>
        {
            [CheapHoursApiOptions.BaseUrlSetting] = "http://api.example.test",
            [CheapHoursApiOptions.ExecuteApiKeySetting] = _executeKey,
        });

        var error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<CheapHoursReadClient>());

        Assert.Contains(CheapHoursApiOptions.BaseUrlSetting, error.Message, StringComparison.Ordinal);
        Assert.Contains(CheapHoursApiOptions.ReadApiKeySetting, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(_executeKey, error.Message, StringComparison.Ordinal);
    }

    private static ServiceProvider Register(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection()
            .AddCheapHoursApi(configuration.GetSection(CheapHoursApiOptions.SectionName))
            .BuildServiceProvider();
    }

    private CheapHoursApiOptions Valid() => new()
    {
        BaseUrl = new Uri("https://api.example.test"),
        ReadApiKey = _readKey,
        ExecuteApiKey = _executeKey,
        Timeout = TimeSpan.FromSeconds(10),
    };

    private static ValidateOptionsResult Validate(CheapHoursApiOptions options) =>
        new CheapHoursApiOptionsValidator().Validate(null, options);

    private string AssertFailsNaming(CheapHoursApiOptions options, string setting)
    {
        var result = Validate(options);

        Assert.True(result.Failed, $"Expected {setting} to fail.");
        var failure = Assert.Single(result.Failures!);
        Assert.StartsWith(setting + " ", failure, StringComparison.Ordinal);
        Assert.DoesNotContain(_readKey, failure, StringComparison.Ordinal);
        Assert.DoesNotContain(_executeKey, failure, StringComparison.Ordinal);
        return failure;
    }
}
