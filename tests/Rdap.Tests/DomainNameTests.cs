namespace Rdap.Tests;

public sealed class DomainNameTests
{
    [Theory]
    [InlineData("example.com", "example.com")]
    [InlineData(" Example.COM. ", "example.com")]
    [InlineData("bücher.example", "xn--bcher-kva.example")]
    [InlineData("_dmarc.example.com", "_dmarc.example.com")]
    [InlineData("xn--bcher-kva.example", "xn--bcher-kva.example")]
    public void Normalises(string input, string expected)
    {
        Assert.Equal(expected, DomainName.ToAscii(input, "name"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("a..b")]
    [InlineData("exa mple.com")]
    [InlineData("example.com/path")]
    public void Rejects(string input)
    {
        var ex = Assert.Throws<ArgumentException>(() => DomainName.ToAscii(input, "name"));
        Assert.Equal("name", ex.ParamName);
    }

    [Fact]
    public void Rejects_names_longer_than_253_characters()
    {
        var name = string.Join('.', Enumerable.Repeat(new string('a', 63), 4)) + ".example";
        Assert.Throws<ArgumentException>(() => DomainName.ToAscii(name, "name"));
    }
}
