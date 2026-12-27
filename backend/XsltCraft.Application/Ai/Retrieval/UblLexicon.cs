using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Retrieval;

/// <param name="Triggers">Türkçe söyleyişler; çok sözcüklüler ardışık kök dizisi olarak aranır.</param>
/// <param name="Names">XPath/öznitelik değerlerinde aranacak adlar (ön eksiz).</param>
/// <param name="Scope">Parti/satır gibi kapsam kavramı: tek başına değil, başka kavramın yerini daraltır.</param>
internal sealed record UblConcept(string[] Triggers, string[] Names, bool Scope = false);

/// <summary>
/// Kullanıcının günlük Türkçesi ile UBL-TR eleman adları arasındaki köprü: "alıcının telefonu" →
/// AccountingCustomerParty + Telephone. Yalnız arama içindir; modele kural olarak verilmez.
/// </summary>
internal static class UblLexicon
{
    public static readonly UblConcept[] Concepts =
    [
        new(["satıcı", "gönderici", "gönderen", "firma", "firmamız", "şirket", "şirketimiz", "tedarikçi", "düzenleyen", "satan"],
            ["AccountingSupplierParty", "DespatchSupplierParty", "SellerSupplierParty"], Scope: true),
        new(["alıcı", "müşteri", "sayın", "teslim alan", "alan firma"],
            ["AccountingCustomerParty", "DeliveryCustomerParty", "BuyerCustomerParty"], Scope: true),
        new(["taşıyıcı", "nakliyeci", "kargo"], ["CarrierParty", "ShipmentStage"], Scope: true),

        new(["telefon", "tel"], ["Telephone"]),
        new(["faks", "fax"], ["Telefax"]),
        new(["e-posta", "eposta", "mail", "email", "e-mail"], ["ElectronicMail"]),
        new(["web", "internet", "web site", "websitesi"], ["WebsiteURI"]),
        new(["adres", "sokak", "cadde", "mahalle"], ["PostalAddress", "StreetName", "BuildingNumber", "BuildingName", "Room", "Party_Adress"]),
        new(["il", "şehir"], ["CityName"]),
        new(["ilçe", "semt"], ["CitySubdivisionName"]),
        new(["posta kodu"], ["PostalZone"]),
        new(["ülke"], ["Country"]),
        new(["vergi dairesi", "vd"], ["PartyTaxScheme"]),
        new(["vkn", "vergi no", "vergi kimlik", "tckn", "tc kimlik", "kimlik no"], ["PartyIdentification", "VKN", "TCKN"]),
        new(["mersis"], ["MERSISNO", "PartyIdentification"]),
        new(["ticaret sicil", "sicil no"], ["TICARETSICILNO", "PartyIdentification"]),
        new(["ünvan", "unvan", "firma ad", "şirket ad", "müşteri ad", "alıcı ad", "satıcı ad"], ["PartyName", "FirstName", "FamilyName"]),

        new(["ettn", "uuid"], ["UUID"]),
        new(["fatura no", "belge no", "irsaliye no"], ["Invoice/cbc:ID", "DespatchAdvice/cbc:ID"]),
        new(["fatura tarih", "düzenleme tarih", "irsaliye tarih", "belge tarih"], ["IssueDate"]),
        new(["saat", "düzenleme zaman", "düzenleme saat"], ["IssueTime"]),
        new(["senaryo"], ["ProfileID"]),
        new(["fatura tip", "irsaliye tip", "belge tip"], ["InvoiceTypeCode", "DespatchAdviceTypeCode"]),
        new(["özelleştirme"], ["CustomizationID"]),
        new(["fatura bilgi", "irsaliye bilgi", "belge bilgi", "üst bilgi"], ["CustomizationID", "ProfileID", "UUID"]),
        new(["sipariş"], ["OrderReference"]),
        new(["irsaliye"], ["DespatchDocumentReference", "DespatchAdvice"]),
        new(["vade", "son ödeme", "ödeme tarih"], ["PaymentDueDate", "paymentDueDate", "PaymentTerms"]),
        new(["ödeme şekil", "ödeme yöntem"], ["PaymentMeansCode"]),
        new(["iban", "banka", "hesap no", "hesap"], ["PayeeFinancialAccount", "FinancialInstitution", "PaymentMeans"]),
        new(["not", "notlar", "açıklama"], ["Note"]),
        new(["dönem"], ["InvoicePeriod"]),
        new(["iade"], ["BillingReference", "InvoiceDocumentReference"]),

        new(["sıra no", "sıra"], ["InvoiceLine/cbc:ID", "DespatchLine/cbc:ID"]),
        new(["mal hizmet", "ürün ad", "ürün", "malzeme", "kalem", "stok ad"], ["Item/cbc:Name", "Item"]),
        new(["ürün kod", "stok kod", "malzeme kod"], ["SellersItemIdentification", "BuyersItemIdentification", "ManufacturersItemIdentification"]),
        new(["barkod"], ["StandardItemIdentification", "ManufacturersItemIdentification", "BuyersItemIdentification"]),
        new(["miktar", "adet"], ["InvoicedQuantity", "DeliveredQuantity"]),
        new(["birim", "ölçü birim"], ["unitCode"]),
        new(["birim fiyat", "fiyat"], ["PriceAmount"]),
        new(["iskonto", "indirim", "arttırım", "artırım"], ["AllowanceCharge", "AllowanceTotalAmount"]),
        new(["iskonto oran", "indirim oran"], ["MultiplierFactorNumeric"]),
        new(["iskonto neden", "indirim neden"], ["AllowanceChargeReason"]),
        new(["kdv", "vergi"], ["TaxTotal", "TaxSubtotal", "TaxAmount"]),
        new(["kdv oran", "vergi oran"], ["Percent"]),
        new(["kdv tutar", "vergi tutar"], ["TaxAmount"]),
        new(["tevkifat"], ["WithholdingTaxTotal"]),
        new(["muafiyet", "istisna"], ["TaxExemptionReason", "TaxExemptionReasonCode"]),
        new(["mal hizmet tutar", "satır tutar", "satır toplam"], ["LineExtensionAmount"]),

        new(["mal hizmet toplam", "toplam mal"], ["LegalMonetaryTotal", "LineExtensionAmount"]),
        new(["vergiler dahil", "kdv dahil", "vergi dahil"], ["TaxInclusiveAmount"]),
        new(["kdv hariç", "vergi hariç", "matrah"], ["TaxExclusiveAmount", "TaxableAmount"]),
        new(["ödenecek", "ödenecek tutar", "genel toplam"], ["PayableAmount"]),
        new(["toplam", "toplamlar"], ["LegalMonetaryTotal"]),
        new(["para birim", "döviz", "kur"], ["DocumentCurrencyCode", "PricingExchangeRate", "CalculationRate", "currencyID"]),

        new(["sevk tarih", "fiili sevk"], ["ActualDespatchDate"]),
        new(["sevk zaman", "sevk saat"], ["ActualDespatchTime"]),
        new(["plaka", "araç"], ["LicensePlateID", "TransportMeans", "TransportHandlingUnit"]),
        new(["şoför", "sürücü"], ["DriverPerson"]),
        new(["teslimat", "teslim"], ["Delivery", "DeliveryAddress"]),
        new(["gtip"], ["RequiredCustomsID"]),
    ];

    /// <summary>Görünüm sözleri → HTML/CSS izleri (öznitelik ya da eleman adı).</summary>
    public static readonly (string[] Triggers, string[] Elements, string[] Values)[] Visuals =
    [
        (["logo", "resim", "görsel"], ["img"], ["logo"]),
        (["imza", "kaşe", "mühür"], ["img"], ["imza", "kase", "signature"]),
        (["karekod", "kare kod", "qr", "qrcode", XsltNodeIndex.QrDataId], [], ["qrcode", XsltNodeIndex.QrDataId]),
        (["yazı tip", "font", "yazı boyut", "tüm yazı", "kenar boşluk", "kağıt", "sayfa kenar", "a4", "a5", "stil", "css",
          "arka plan", "arkaplan", "zemin", "kenar çizgi", "kenarlık", "çerçeve", "çizgi", "sayfa boyut"], ["style"], ["body"]),
    ];
}
