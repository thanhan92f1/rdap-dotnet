using System.Text.Json;
using Rdap.JCard;
using Rdap.Models;
using Rdap.Serialization;

namespace Rdap.Tests;

public sealed class JCardTests
{
    private static VCard Contact()
    {
        var entity = JsonSerializer.Deserialize(FakeServer.Fixture("entity-EX1-EXAMPLE.json"), RdapJsonContext.Default.RdapEntity)!;
        return entity.Contact!;
    }

    [Fact]
    public void Reads_the_common_properties()
    {
        var card = Contact();
        Assert.Equal("Jane Example", card.FullName);
        Assert.Equal("individual", card.Kind);
        Assert.Equal("Example Networks", card.Organization);
        Assert.Equal("Network Engineer", card.Title);
        Assert.Equal("Technical contact", card.Role);
    }

    [Fact]
    public void Strips_uri_schemes_from_emails_and_phones()
    {
        var card = Contact();
        Assert.Equal(new[] { "jane@example.com", "noc@example.com" }, card.Emails);
        Assert.Equal(2, card.Telephones.Count);
        Assert.Equal("+1-555-555-0100;ext=102", card.Telephones[0].Number);
        Assert.Equal(new[] { "work", "voice" }, card.Telephones[0].Types);
        Assert.False(card.Telephones[0].IsFax);
        Assert.True(card.Telephones[1].IsFax);
    }

    [Fact]
    public void Keeps_address_components_by_position()
    {
        var address = Contact().Addresses[0];
        Assert.Null(address.PostOfficeBox);
        Assert.Equal("Suite 4", address.ExtendedAddress);
        Assert.Equal("123 Example Street, Building B", address.Street);
        Assert.Equal("Anytown", address.Locality);
        Assert.Equal("ZZ", address.Region);
        Assert.Equal("00000", address.PostalCode);
        Assert.Equal("Exampleland", address.Country);
        Assert.Equal("123 Example Street, Suite 4, Anytown, ZZ 00000", address.ToString());
    }

    [Fact]
    public void Address_without_label_joins_components()
    {
        var address = Contact().Addresses[1];
        Assert.Equal("VN", address.CountryCode);
        Assert.Equal("1 Example Road, Hanoi, 100000, VN", address.ToString());
    }

    [Fact]
    public void Skips_malformed_properties_and_keeps_the_rest()
    {
        var card = Contact();
        Assert.Equal(12, card.Properties.Count);
        var org = Assert.Single(card.Properties, p => p.Name == "org");
        Assert.Equal("Example Networks Operations", org.Text);
        Assert.Equal("text", org.ValueType);
        var tel = card.Properties.First(p => p.Name == "tel");
        Assert.Equal("work,voice", tel.Parameters["TYPE"]);
        Assert.Equal("1", tel.Parameters["pref"]);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"vcard\"")]
    [InlineData("[]")]
    [InlineData("[\"vcard\"]")]
    [InlineData("[\"other\", []]")]
    [InlineData("[\"vcard\", {}]")]
    public void Invalid_documents_give_no_contact(string json)
    {
        using var document = JsonDocument.Parse(json);
        Assert.Null(JCardParser.Parse(document.RootElement.Clone()));
    }

    [Fact]
    public void Missing_vcard_gives_no_contact()
    {
        Assert.Null(JCardParser.Parse(null));
        Assert.Null(new RdapEntity().Contact);
    }

    [Fact]
    public void Empty_full_name_is_null()
    {
        using var document = JsonDocument.Parse("[\"vcard\", [[\"fn\", {}, \"text\", \"  \"], [\"version\", {}, \"text\", \"4.0\"]]]");
        var card = JCardParser.Parse(document.RootElement.Clone())!;
        Assert.Null(card.FullName);
        Assert.Empty(card.Emails);
        Assert.Equal(2, card.Properties.Count);
    }

    [Fact]
    public void Property_count_is_capped()
    {
        var items = string.Join(",", Enumerable.Repeat("[\"note\", {}, \"text\", \"x\"]", 1500));
        using var document = JsonDocument.Parse("[\"vcard\", [" + items + "]]");
        Assert.Equal(1000, JCardParser.Parse(document.RootElement.Clone())!.Properties.Count);
    }
}
