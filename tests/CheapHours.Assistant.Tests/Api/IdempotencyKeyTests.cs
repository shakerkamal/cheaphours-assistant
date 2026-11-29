using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Api;

public sealed class IdempotencyKeyTests
{
    [Fact]
    public void Two_new_keys_differ_and_each_is_valid_for_CheapHours()
    {
        var first = IdempotencyKey.New();
        var second = IdempotencyKey.New();

        Assert.NotEqual(first, second);
        Assert.True(IdempotencyKey.TryParse(first.Value, out _));
        Assert.True(IdempotencyKey.TryParse(second.Value, out _));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("plan_8812:confirm")]
    [InlineData("!~")]
    public void A_key_of_visible_ASCII_parses(string value) => Assert.Equal(value, IdempotencyKey.Parse(value).Value);

    [Fact]
    public void A_key_of_255_characters_parses() => Assert.True(IdempotencyKey.TryParse(new string('k', 255), out _));

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("two words")]
    [InlineData("tab\there")]
    [InlineData("line\nbreak")]
    [InlineData("nul\u0000")]
    [InlineData("umlaut-\u00e4")]
    public void An_invalid_key_is_refused(string? value)
    {
        Assert.False(IdempotencyKey.TryParse(value, out var key));
        Assert.Null(key.Value);
        Assert.Throws<FormatException>(() => IdempotencyKey.Parse(value!));
    }

    [Fact]
    public void A_key_of_256_characters_is_refused() => Assert.False(IdempotencyKey.TryParse(new string('k', 256), out _));
}
