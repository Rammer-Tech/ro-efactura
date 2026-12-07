using FluentAssertions;
using RoEFactura.Generation;
using RoEFactura.Tests.Generation.TestData;
using Xunit;

namespace RoEFactura.Tests.Generation;

/// <summary>
/// A rejection message names the field and the reason, never the rejected value: a tax id can be a personal
/// code (CNP) and the messages reach logs. Each case puts a recognizable value into one invalid input.
/// </summary>
public class GuardMessagePrivacyTests
{
    [Theory]
    [InlineData("InvoiceNumberNoDigit", "BR-RO-010", "Number", "NODIGITSENTINEL")]
    [InlineData("Currency", "BR-CL-04", "CurrencyCode", "Q9Z7")]
    [InlineData("CurrencyWithoutRate", "BR-RO-030", "VatCurrencyRate", "QZX")]
    [InlineData("SellerCui", "BR-CO-26", "Seller.Cui", "CUI-SENTINEL-99")]
    [InlineData("SellerCountryNotRo", "scope-v1", "Seller.Address.CountryCode", "ZW")]
    [InlineData("QuantityDecimals", "BT-129", "Lines[0].Quantity", "1.23456")]
    [InlineData("PriceDecimals", "BT-146", "Lines[0].UnitPrice", "9.876543")]
    [InlineData("LineOverflow", "BT-131", "Lines[0]", "10000000000")]
    [InlineData("UnitCode", "BR-CL-23", "Lines[0].UnitCode", "SENTINELUC")]
    [InlineData("VatCategory", "BR-CL-18", "Lines[0].VatCategory", "77")]
    [InlineData("VatRateDecimals", "BT-152", "Lines[0].VatRate", "21.123")]
    [InlineData("BuyerVatIdPrefix", "BR-CO-09", "Buyer.VatId", "QQ12345SENT")]
    [InlineData("BuyerNoEmittableId", "BR-RO-120", "Buyer.LegalRegistrationId", "DE123456789")]
    [InlineData("ExemptionReasonCode", "BR-CL-22", "VatExemption.ReasonCode", "NOTVATEX-SENT")]
    [InlineData("BuyerCounty", "BR-RO-111", "Buyer.Address.County", "Atlantida")]
    [InlineData("BuyerBucharestCity", "BR-RO-101", "Buyer.Address.City", "Pipera Sentinel")]
    [InlineData("BuyerCountryCode", "BR-CL-14", "Buyer.Address.CountryCode", "Q1")]
    [InlineData("InvalidIban", "BT-84", "Payment.Iban", "RO49AAAA1B31007593840001")]
    public void GuardMessage_RejectedDocument_NeverContainsDocumentValue(
        string caseName, string ruleId, string paramName, string sentinel)
    {
        EInvoiceDocument document = InvalidDocument(caseName);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => new EInvoiceXmlGenerator().Generate(document));

        exception.Message.Should().StartWith($"[{ruleId}]");
        exception.ParamName.Should().Be(paramName);
        exception.Message.Contains(sentinel, StringComparison.OrdinalIgnoreCase)
            .Should().BeFalse($"the message must not contain the rejected value, but was: {exception.Message}");
    }

    [Theory]
    [InlineData("ToCountyCode", "BR-RO-110", "county", "Atlantida")]
    [InlineData("ToBucharestSector", "BR-RO-100", "city", "Sector 7 Sentinel")]
    [InlineData("ConvertBucharestNoSector", "BR-RO-100", "city", "Pipera Sentinel")]
    public void ConverterMessage_RejectedInput_NeverContainsInput(
        string caseName, string ruleId, string paramName, string sentinel)
    {
        Action act = caseName switch
        {
            "ToCountyCode" => () => RomanianAddressConverter.ToCountyCode(sentinel),
            "ToBucharestSector" => () => RomanianAddressConverter.ToBucharestSector(sentinel),
            "ConvertBucharestNoSector" => () => RomanianAddressConverter.Convert("București", sentinel),
            _ => throw new InvalidOperationException($"Unknown case {caseName}.")
        };

        ArgumentException exception = act.Should().Throw<ArgumentException>().Which;

        exception.Message.Should().StartWith($"[{ruleId}]");
        exception.ParamName.Should().Be(paramName);
        exception.Message.Contains(sentinel, StringComparison.OrdinalIgnoreCase)
            .Should().BeFalse($"the message must not contain the rejected value, but was: {exception.Message}");
    }

    private static EInvoiceDocument InvalidDocument(string caseName)
    {
        EInvoiceDocument valid = EInvoiceTestCases.B2BRoVatPayerBuyer();

        return caseName switch
        {
            "InvoiceNumberNoDigit" => valid with { Number = "NODIGITSENTINEL" },
            "Currency" => valid with { CurrencyCode = "Q9Z7" },
            "CurrencyWithoutRate" => valid with { CurrencyCode = "QZX", VatCurrencyRate = null },
            "SellerCui" => valid with { Seller = valid.Seller with { Cui = "CUI-SENTINEL-99" } },
            "SellerCountryNotRo" => valid with
            {
                Seller = valid.Seller with { Address = valid.Seller.Address with { CountryCode = "ZW" } }
            },
            "QuantityDecimals" => WithFirstLine(valid, line => line with { Quantity = 1.23456m }),
            "PriceDecimals" => WithFirstLine(valid, line => line with { UnitPrice = 9.876543m }),
            "LineOverflow" => WithFirstLine(valid, line => line with
            {
                Quantity = 100000000000000000000m,
                UnitPrice = 10000000000m
            }),
            "UnitCode" => WithFirstLine(valid, line => line with { UnitCode = "SENTINELUC" }),
            "VatCategory" => WithFirstLine(valid, line => line with { VatCategory = (EInvoiceVatCategory)77 }),
            "VatRateDecimals" => WithFirstLine(valid, line => line with { VatRate = 21.123m }),
            "BuyerVatIdPrefix" => valid with { Buyer = valid.Buyer with { VatId = "QQ12345SENT" } },
            "BuyerNoEmittableId" => EInvoiceTestCases.NonVatPayerSeller() with
            {
                Buyer = EInvoiceTestCases.ForeignBuyer().Buyer with { LegalRegistrationId = null }
            },
            "ExemptionReasonCode" => EInvoiceTestCases.MixedRates() with
            {
                VatExemption = EInvoiceTestCases.MixedRates().VatExemption! with { ReasonCode = "NOTVATEX-SENT" }
            },
            "BuyerCounty" => WithBuyerAddress(valid, address => address with { County = "Atlantida" }),
            "BuyerBucharestCity" => WithBuyerAddress(valid, address => address with { City = "Pipera Sentinel" }),
            "BuyerCountryCode" => WithBuyerAddress(valid, address => address with { CountryCode = "Q1" }),
            "InvalidIban" => valid with { Payment = new EInvoicePayment("RO49AAAA1B31007593840001") },
            _ => throw new InvalidOperationException($"Unknown case {caseName}.")
        };
    }

    private static EInvoiceDocument WithFirstLine(EInvoiceDocument document, Func<EInvoiceLine, EInvoiceLine> change)
    {
        return document with { Lines = [change(document.Lines[0]), .. document.Lines.Skip(1)] };
    }

    private static EInvoiceDocument WithBuyerAddress(EInvoiceDocument document, Func<EInvoiceAddress, EInvoiceAddress> change)
    {
        return document with { Buyer = document.Buyer with { Address = change(document.Buyer.Address) } };
    }
}
