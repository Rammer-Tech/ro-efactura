using System.Xml.Linq;
using FluentAssertions;
using RoEFactura.Extensions;
using RoEFactura.Generation;
using RoEFactura.Tests.Generation.TestData;
using UblSharp;
using Xunit;

namespace RoEFactura.Tests.Generation;

/// <summary>
/// The optional payment instruction texts of <see cref="EInvoicePayment"/> (BT-82, BT-83, BT-85): where they
/// are emitted, how the guard checks them, and that a payment without them is emitted as before.
/// </summary>
public class PaymentInstructionsTests
{
    [Fact]
    public void PaymentInstructions_AllNull_EmitsTodaysPaymentMeansBlock()
    {
        string expected = string.Join(Environment.NewLine,
            "  <cac:PaymentMeans>",
            "    <cbc:PaymentMeansCode>30</cbc:PaymentMeansCode>",
            "    <cac:PayeeFinancialAccount>",
            "      <cbc:ID>RO49AAAA1B31007593840000</cbc:ID>",
            "    </cac:PayeeFinancialAccount>",
            "  </cac:PaymentMeans>");

        GeneratedXml xml = GeneratedXml.From(EInvoiceTestCases.B2BRoVatPayerBuyer());

        xml.Text.Should().Contain(expected);
    }

    [Fact]
    public void PaymentInstructions_BlankValues_BytesEqualAllNull()
    {
        byte[] withoutTexts = GeneratedXml.From(EInvoiceTestCases.B2BRoVatPayerBuyer()).Bytes;

        foreach (string blank in new[] { "", "   ", "\t\n " })
        {
            EInvoicePayment payment = new(EInvoiceTestCases.Iban)
            {
                PaymentMeansText = blank,
                RemittanceInformation = blank,
                AccountName = blank
            };

            Generate(payment).Bytes.Should().Equal(withoutTexts);
        }
    }

    [Fact]
    public void PaymentInstructions_AllSet_EmitsTrimmedValues()
    {
        GeneratedXml xml = Generate(AllSet());

        XElement code = xml.Element($"{PaymentMeansPath}/cbc:PaymentMeansCode")!;
        code.Value.Should().Be("30");
        code.Attribute("name")!.Value.Should().Be("Transfer bancar");
        xml.Value($"{PaymentMeansPath}/cbc:PaymentID").Should().Be("Factura TST-E8-0001");
        xml.Value($"{PaymentMeansPath}/cac:PayeeFinancialAccount/cbc:Name").Should().Be("SC Test Generator SRL");
        xml.Value($"{PaymentMeansPath}/cac:PayeeFinancialAccount/cbc:ID").Should().Be(EInvoiceTestCases.Iban);
    }

    [Fact]
    public void PaymentInstructions_AllSet_ChildOrderFollowsUbl()
    {
        GeneratedXml xml = Generate(AllSet());

        xml.Element(PaymentMeansPath)!.Elements().Select(element => element.Name.LocalName)
            .Should().Equal("PaymentMeansCode", "PaymentID", "PayeeFinancialAccount");
        xml.Element($"{PaymentMeansPath}/cac:PayeeFinancialAccount")!.Elements().Select(element => element.Name.LocalName)
            .Should().Equal("ID", "Name");
    }

    [Fact]
    public void PaymentInstructions_AllSet_PassesLocalValidator()
    {
        GeneratedXml xml = Generate(AllSet());

        xml.ValidateLocally().Errors.Should().BeEmpty();

        InvoiceType invoice = UblSharpExtensions.LoadInvoiceFromXml(xml.Text)!;
        invoice.PaymentMeans.Should().ContainSingle()
            .Which.PaymentID[0].Value.Should().Be("Factura TST-E8-0001");
    }

    [Theory]
    [InlineData("PaymentMeansText")]
    [InlineData("RemittanceInformation")]
    [InlineData("AccountName")]
    public void PaymentInstructions_OnlyOneSet_EmitsOnlyThatField(string property)
    {
        GeneratedXml xml = Generate(With(property, "Valoare test"));

        string? meansText = xml.Element($"{PaymentMeansPath}/cbc:PaymentMeansCode")!.Attribute("name")?.Value;
        string? remittance = xml.Value($"{PaymentMeansPath}/cbc:PaymentID");
        string? accountName = xml.Value($"{PaymentMeansPath}/cac:PayeeFinancialAccount/cbc:Name");

        meansText.Should().Be(property == "PaymentMeansText" ? "Valoare test" : null);
        remittance.Should().Be(property == "RemittanceInformation" ? "Valoare test" : null);
        accountName.Should().Be(property == "AccountName" ? "Valoare test" : null);
    }

    [Theory]
    [InlineData("PaymentMeansText", 100)]
    [InlineData("RemittanceInformation", 140)]
    [InlineData("AccountName", 200)]
    public void PaymentInstructions_AtMaxLength_Generates(string property, int max)
    {
        string value = new('A', max);

        GeneratedXml xml = Generate(With(property, value));

        Emitted(xml, property).Should().Be(value);
    }

    [Theory]
    [InlineData("PaymentMeansText", 100, "BR-RO-L1016")]
    [InlineData("RemittanceInformation", 140, "BR-RO-L140")]
    [InlineData("AccountName", 200, "BR-RO-L208")]
    public void PaymentInstructions_OverMaxLength_ThrowsRuleIdAndParamName(string property, int max, string ruleId)
    {
        EInvoicePayment payment = With(property, new string('Z', max + 1));

        ArgumentException exception = Assert.Throws<ArgumentException>(() => Generate(payment));

        exception.Message.Should().StartWith($"[{ruleId}]").And.Contain($"must not exceed {max} characters");
        exception.Message.Should().NotContain("ZZZZ");
        exception.ParamName.Should().Be($"Payment.{property}");
    }

    [Theory]
    [InlineData("PaymentMeansText", 100)]
    [InlineData("RemittanceInformation", 140)]
    [InlineData("AccountName", 200)]
    public void PaymentInstructions_LongOnlyBeforeNormalizeSpace_Generates(string property, int max)
    {
        // Longer than the limit as written; exactly the limit after XPath normalize-space, which ANAF measures.
        string value = "  " + new string('A', max - 2) + " \t\n " + "A" + "  ";

        GeneratedXml xml = Generate(With(property, value));

        Emitted(xml, property).Should().NotBeNull();
    }

    [Theory]
    [InlineData("PaymentMeansText", "BT-82")]
    [InlineData("RemittanceInformation", "BT-83")]
    [InlineData("AccountName", "BT-85")]
    public void PaymentInstructions_InvalidXmlCharacter_ThrowsTermIdAndParamName(string property, string termId)
    {
        EInvoicePayment payment = With(property, "Text\u000Bvalue");

        ArgumentException exception = Assert.Throws<ArgumentException>(() => Generate(payment));

        exception.Message.Should().StartWith($"[{termId}]").And.Contain("U+000B");
        exception.ParamName.Should().Be($"Payment.{property}");
    }

    private const string PaymentMeansPath = "/inv:Invoice/cac:PaymentMeans";

    private static GeneratedXml Generate(EInvoicePayment payment)
    {
        return GeneratedXml.From(EInvoiceTestCases.B2BRoVatPayerBuyer() with { Payment = payment });
    }

    private static EInvoicePayment AllSet()
    {
        return new EInvoicePayment(EInvoiceTestCases.Iban)
        {
            PaymentMeansText = "  Transfer bancar  ",
            RemittanceInformation = " Factura TST-E8-0001 ",
            AccountName = " SC Test Generator SRL "
        };
    }

    private static EInvoicePayment With(string property, string? value)
    {
        EInvoicePayment payment = new(EInvoiceTestCases.Iban);
        return property switch
        {
            "PaymentMeansText" => payment with { PaymentMeansText = value },
            "RemittanceInformation" => payment with { RemittanceInformation = value },
            "AccountName" => payment with { AccountName = value },
            _ => throw new InvalidOperationException($"Unknown property {property}.")
        };
    }

    private static string? Emitted(GeneratedXml xml, string property)
    {
        return property switch
        {
            "PaymentMeansText" => xml.Element($"{PaymentMeansPath}/cbc:PaymentMeansCode")!.Attribute("name")?.Value,
            "RemittanceInformation" => xml.Value($"{PaymentMeansPath}/cbc:PaymentID"),
            "AccountName" => xml.Value($"{PaymentMeansPath}/cac:PayeeFinancialAccount/cbc:Name"),
            _ => throw new InvalidOperationException($"Unknown property {property}.")
        };
    }
}
