namespace RoEFactura.Generation;

/// <summary>
/// Payment instructions (BG-16) for a credit transfer: payment means code <c>30</c> (UNCL4461, BR-CL-16)
/// and the payee IBAN (BT-84, BR-50/BR-61). The generator strips whitespace, upper-cases the IBAN and
/// checks the ISO 13616 mod-97 checksum before emitting it. Three optional texts complete the instructions
/// (BT-82, BT-83, BT-85); each is emitted trimmed, and a null or blank one emits nothing.
/// </summary>
/// <param name="Iban">The seller's IBAN, with or without spaces.</param>
public sealed record EInvoicePayment(string Iban)
{
    /// <summary>UNCL4461 payment means code for "Credit transfer" (BT-81).</summary>
    public const string CreditTransferPaymentMeansCode = "30";

    /// <summary>
    /// Payment means text (BT-82), emitted as the <c>name</c> attribute of
    /// <c>cac:PaymentMeans/cbc:PaymentMeansCode</c>. At most 100 characters (BR-RO-L1016). A null or blank
    /// value emits nothing.
    /// </summary>
    public string? PaymentMeansText { get; init; }

    /// <summary>
    /// Remittance information (BT-83), emitted as <c>cac:PaymentMeans/cbc:PaymentID</c>. At most 140
    /// characters (BR-RO-L140). A null or blank value emits nothing.
    /// </summary>
    public string? RemittanceInformation { get; init; }

    /// <summary>
    /// Payee account name (BT-85), emitted as <c>cac:PaymentMeans/cac:PayeeFinancialAccount/cbc:Name</c>. At
    /// most 200 characters (BR-RO-L208). A null or blank value emits nothing.
    /// </summary>
    public string? AccountName { get; init; }
}
