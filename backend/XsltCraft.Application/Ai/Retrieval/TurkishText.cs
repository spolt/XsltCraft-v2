using System.Text;
using System.Text.RegularExpressions;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>
/// Türkçe soru/etiket eşleştirme: harf katlama, sözcüklere ayırma ve sabit önek köklemesi (ilk 5 harf —
/// Türkçe bilgi erişiminde sözlüklü köklemeye yakın başarı verir; "tarihini" ve "Tarihi:" aynı köke iner).
/// Beş harften kısa kökler ek listesiyle ayrıca çözülür ("oranı" → oran, "tipini" → tip).
/// </summary>
internal static partial class TurkishText
{
    private const int StemLength = 5;

    public static string Fold(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (c == '\u0307') continue; // ayrık nokta (İ'nin ayrıştırılmış hâli)
            sb.Append(c switch
            {
                'İ' or 'I' or 'ı' or 'Î' or 'î' => 'i',
                'Ş' or 'ş' => 's',
                'Ç' or 'ç' => 'c',
                'Ğ' or 'ğ' => 'g',
                'Ü' or 'ü' or 'Û' or 'û' => 'u',
                'Ö' or 'ö' => 'o',
                'Â' or 'â' => 'a',
                '\u00A0' => ' ',
                _ => char.ToLowerInvariant(c),
            });
        }
        return sb.ToString();
    }

    /// <summary>Katlanmış harf/rakam sözcükleri, sırasıyla.</summary>
    public static List<string> Words(string s)
    {
        var words = new List<string>();
        var sb = new StringBuilder();
        foreach (var c in Fold(s))
        {
            if (char.IsLetterOrDigit(c)) { sb.Append(c); continue; }
            if (sb.Length > 0) { words.Add(sb.ToString()); sb.Clear(); }
        }
        if (sb.Length > 0) words.Add(sb.ToString());
        return words;
    }

    public static string StemOf(string word)
    {
        if (Irregular.TryGetValue(word, out var fixedStem)) return fixedStem;
        foreach (var root in ShortRoots)
            if (word.Length > root.Length && word.StartsWith(root, StringComparison.Ordinal) && SuffixRe().IsMatch(word[root.Length..]))
                return root;
        if (word.StartsWith("numara", StringComparison.Ordinal)) return "no";
        if (word.Length <= StemLength || word.All(char.IsDigit)) return word;
        return word[..StemLength];
    }

    public static List<string> Stems(string s) => [.. Words(s).Select(StemOf)];

    private static readonly string[] ShortRoots =
    [
        "logo", "ettn", "iban", "vade", "oran", "yazi", "imza", "kase", "saat", "tckn", "font", "stil", "sira", "adet", "ulke", "ilce",
        "kod", "tip", "not", "plan", "mal", "kdv", "vkn", "tel", "kur", "kap", "no", "ad", "il", "qr",
    ];

    private static readonly Dictionary<string, string> Irregular = new(StringComparer.Ordinal)
    {
        ["ile"] = "ile",
        ["ada"] = "ada",
        ["nota"] = "nota",
        ["num"] = "no",
        ["nu"] = "no",
        ["isim"] = "ad",
        ["ismi"] = "ad",
        ["ismini"] = "ad",
        ["hesabi"] = "hesap",
        ["hesabin"] = "hesap",
        ["hesabini"] = "hesap",
        ["rengi"] = "renk",
        ["rengini"] = "renk",
        ["mail"] = "mail",
        ["maili"] = "mail",
        ["mali"] = "mali",
        ["kodlama"] = "kodlama",
        ["ilk"] = "ilk",
        ["ili"] = "il",
        ["arkaplan"] = "arka",
    };

    [GeneratedRegex("^(?:lar|ler)?(?:i|u|si|su|m|im|um|imiz|umuz|miz|muz|in|un)?(?:n|y)?(?:i|u|a|e|da|de|ta|te|dan|den|tan|ten|in|un|la|le|li|lu|siz|suz)?(?:ki)?$")]
    private static partial Regex SuffixRe();

    /// <summary>Konum bildirmeyen sözcükler: istek fiilleri, bağlaçlar, biçim/yön sözleri.</summary>
    private static readonly HashSet<string> Stop = [.. (
        "ve veya ile icin bir bu su o da de mi mu ki gibi kadar daha cok az en her hic ne neden nasil nerede nereye nereden hangi kim " +
        "istiyorum isterim lutfen olsun olmasin olarak olan olacak yap yapar yapin yapalim yapabilir misin musun " +
        "degistir degistirir degisik degisiklik kaldir kaldirir sil silin gizle gizlensin goster gosterilsin gorunsun gorunmesin gorunmuyor gorunuyor " +
        "ekle ekleyin eklensin cikar cikart cikiyor yaz yazsin yazmasin yazan yaziyor yaziliyor yazi getir tasi al koy ver duzelt duzenle ayarla kullaniliyor kullan " +
        "yer yeri yerine alan alani alanini kisim kismi bolum bolumu bolumunu icinde icindeki uzerinde alt altina ust ustune yanina altinda altindaki ustunde ustundeki yaninda yanindaki sagina soluna " +
        "sablon sablonda sablonu xslt xsl xml dosya dosyada kod belge belgede ekranda ciktida onizlemede bilgi bilgisi bilgileri " +
        "sadece yalnizca tum tumu butun ayni baska diger yeni eski simdi sonra once var yok ben biz bana benim yanlis dogru " +
        "kirmizi mavi yesil siyah beyaz gri renk renkli kalin koyu ince italik bold buyut kucult buyuk kucuk px punto piksel ondalik ondalikli hane " +
        "sag sol saga sola orta ortala ortaya hizala hizali yasla genislik genisligi genislet daralt yukseklik satir satiri satirini satirlar kolon kolonu kolonunu sutun sutunu sutununu tablo tablosu tablosunda tablosundaki tabloda baslik basligi basligini " +
        "nedir geliyor gelir calisiyor calismiyor soyle acikla anlat bul bicim biciminde format formati").Split(' ').Select(StemOf)];

    public static bool IsStop(string stem) => stem.Length < 2 || Stop.Contains(stem);

    /// <summary>Tek başına yer göstermeyen genel alan sözcükleri; yalnız başka sözcükle birlikte ağırlık taşır.</summary>
    private static readonly HashSet<string> Generic = [.. "no ad kod tip tarih tutar oran toplam bilgi fatura irsaliye belge".Split(' ').Select(StemOf)];

    public static bool IsGeneric(string stem) => Generic.Contains(stem);
}
