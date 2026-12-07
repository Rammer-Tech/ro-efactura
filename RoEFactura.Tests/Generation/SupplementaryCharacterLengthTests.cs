using FluentAssertions;
using FluentValidation.Results;
using RoEFactura.Extensions;
using RoEFactura.Generation;
using RoEFactura.Tests.Generation.TestData;
using RoEFactura.Validation;
using Xunit;

namespace RoEFactura.Tests.Generation;

/// <summary>
/// ANAF measures text limits with XPath <c>string-length</c>, which counts characters (code points): a
/// character outside the Basic Multilingual Plane counts once, although .NET stores it as two UTF-16 units.
/// Covers the generator guard and the local validator.
/// </summary>
public class SupplementaryCharacterLengthTests
{
    private const string Marker = "LENGTHMARKER1";

    [Theory]
    [InlineData("Payment.PaymentMeansText", 100)]
    [InlineData("Payment.RemittanceInformation", 140)]
    [InlineData("Payment.AccountName", 200)]
    [InlineData("Notes[0]", 300)]
    public void Generate_SupplementaryCharactersAtMaxLength_Generates(string member, int max)
    {
        GeneratedXml xml = GeneratedXml.From(DocumentWith(member, Supplementary(max)));

        xml.Text.Should().Contain(Supplementary(max));
        xml.ValidateLocally().Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Payment.PaymentMeansText", 100, "BR-RO-L1016")]
    [InlineData("Payment.RemittanceInformation", 140, "BR-RO-L140")]
    [InlineData("Payment.AccountName", 200, "BR-RO-L208")]
    [InlineData("Notes[0]", 300, "BR-RO-L302")]
    public void Generate_SupplementaryCharactersOverMaxLength_Throws(string member, int max, string ruleId)
    {
        EInvoiceDocument document = DocumentWith(member, Supplementary(max + 1));

        ArgumentException exception = Assert.Throws<ArgumentException>(() => new EInvoiceXmlGenerator().Generate(document));

        exception.Message.Should().StartWith($"[{ruleId}]");
        exception.ParamName.Should().Be(member);
    }

    [Theory]
    [InlineData("InvoiceNumber", 200)]
    [InlineData("InvoiceNote", 300)]
    [InlineData("LineNote", 300)]
    [InlineData("ItemName", 100)]
    [InlineData("ItemDescription", 200)]
    public void LocalValidator_SupplementaryCharactersAtMaxLength_IsAccepted(string field, int max)
    {
        // The leading digit keeps the invoice number valid (BR-RO-010) and counts toward the limit.
        ValidationResult result = ValidateWithValue(field, "1" + Supplementary(max - 1));

        result.Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("InvoiceNumber", 200, "BR-RO-L200")]
    [InlineData("InvoiceNote", 300, "BR-RO-L300")]
    [InlineData("LineNote", 300, "BR-RO-L300")]
    [InlineData("ItemName", 100, "BR-RO-L100")]
    [InlineData("ItemDescription", 200, "BR-RO-L200")]
    public void LocalValidator_SupplementaryCharactersOverMaxLength_IsRejected(string field, int max, string ruleId)
    {
        ValidationResult result = ValidateWithValue(field, "1" + Supplementary(max));

        result.Errors.Select(error => error.ErrorCode).Should().Contain(ruleId);
    }

    /// <summary><paramref name="count"/> characters of U+1F600, i.e. twice as many UTF-16 units.</summary>
    private static string Supplementary(int count)
    {
        return string.Concat(Enumerable.Repeat(char.ConvertFromUtf32(0x1F600), count));
    }

    private static EInvoiceDocument DocumentWith(string member, string value)
    {
        EInvoiceDocument valid = EInvoiceTestCases.B2BRoVatPayerBuyer();
        EInvoicePayment payment = new(EInvoiceTestCases.Iban);

        return member switch
        {
            "Payment.PaymentMeansText" => valid with { Payment = payment with { PaymentMeansText = value } },
            "Payment.RemittanceInformation" => valid with { Payment = payment with { RemittanceInformation = value } },
            "Payment.AccountName" => valid with { Payment = payment with { AccountName = value } },
            "Notes[0]" => valid with { Notes = [value] },
            _ => throw new InvalidOperationException($"Unknown member {member}.")
        };
    }

    /// <summary>
    /// Validates a generated invoice whose <paramref name="field"/> is replaced in the XML, so that a value the
    /// generator itself refuses still reaches the validator.
    /// </summary>
    private static ValidationResult ValidateWithValue(string field, string value)
    {
        EInvoiceDocument valid = EInvoiceTestCases.B2BRoVatPayerBuyer();
        EInvoiceLine first = valid.Lines[0];
        EInvoiceDocument marked = field switch
        {
            "InvoiceNumber" => valid with { Number = Marker },
            "InvoiceNote" => valid with { Notes = [Marker] },
            "LineNote" => valid with { Lines = [first with { Note = Marker }, valid.Lines[1]] },
            "ItemName" => valid with { Lines = [first with { Name = Marker }, valid.Lines[1]] },
            "ItemDescription" => valid with { Lines = [first with { Description = Marker }, valid.Lines[1]] },
            _ => throw new InvalidOperationException($"Unknown field {field}.")
        };

        string xml = GeneratedXml.From(marked).Text.Replace(Marker, value);

        return new RoCiusUblValidator().Validate(UblSharpExtensions.LoadInvoiceFromXml(xml)!);
    }
}
