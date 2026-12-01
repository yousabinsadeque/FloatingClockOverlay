using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace FloatingClockOverlay;

public static class Strings
{
    private static readonly Dictionary<string, Dictionary<string, string>> Table = new()
    {
        ["es"] = new()
        {
            ["Settings…"] = "Configuración…",
            ["Floating Clock Overlay Settings"] = "Configuración de Floating Clock Overlay",
            ["CLOCK"] = "RELOJ",
            ["WINDOW"] = "VENTANA",
            ["GENERAL"] = "GENERAL",
            ["Show Overlay"] = "Mostrar reloj",
            ["Switches the text between white and black to match what's behind the clock"] = "Cambia el texto entre blanco y negro según lo que haya detrás del reloj",
            ["Quit Floating Clock Overlay"] = "Salir de Floating Clock Overlay",
            ["Check for Updates"] = "Buscar actualizaciones",
            ["Automatically Check for Updates"] = "Buscar actualizaciones automáticamente",
            ["Update available"] = "Actualización disponible",
            ["Version {0} is ready to install."] = "La versión {0} está lista para instalarse.",
            ["Skip This Version"] = "Omitir esta versión",
            ["Later"] = "Más tarde",
            ["Update Now"] = "Actualizar ahora",
            ["Downloading…"] = "Descargando…",
            ["Download failed."] = "La descarga falló.",
            ["Couldn't check for updates. Please try again later."] = "No se pudo buscar actualizaciones. Inténtalo más tarde.",
            ["You're up to date (v{0})."] = "Tienes la última versión (v{0}).",
            ["The download is damaged. Please try again."] = "La descarga está dañada. Inténtalo de nuevo.",
            ["Couldn't prepare the update."] = "No se pudo preparar la actualización.",
            ["Show/Hide"] = "Mostrar/Ocultar",
            ["Click-Through (Ctrl+Alt+C)"] = "Clic a través (Ctrl+Alt+C)",
            ["24-hour"] = "24 horas",
            ["Show Seconds"] = "Mostrar segundos",
            ["Show Day of Week"] = "Mostrar día de la semana",
            ["Adaptive Color"] = "Color adaptativo",
            ["Clock Language"] = "Idioma del reloj",
            ["System Default"] = "Predeterminado del sistema",
            ["Reset Position"] = "Restablecer posición",
            ["Quit"] = "Salir",
            ["Created by"] = "Creado por",
            ["Lap {0}"] = "Vuelta {0}",
            ["Timer Finished"] = "Temporizador terminado",
            ["Your countdown timer has reached zero."] = "Tu temporizador ha llegado a cero.",
        },
        ["ar"] = new()
        {
            ["Settings…"] = "الإعدادات…",
            ["Floating Clock Overlay Settings"] = "إعدادات Floating Clock Overlay",
            ["CLOCK"] = "الساعة",
            ["WINDOW"] = "النافذة",
            ["GENERAL"] = "عام",
            ["Show Overlay"] = "إظهار الساعة",
            ["Switches the text between white and black to match what's behind the clock"] = "يبدّل لون النص بين الأبيض والأسود حسب ما خلف الساعة",
            ["Quit Floating Clock Overlay"] = "إنهاء Floating Clock Overlay",
            ["Check for Updates"] = "التحقق من التحديثات",
            ["Automatically Check for Updates"] = "التحقق من التحديثات تلقائيًا",
            ["Update available"] = "يتوفر تحديث",
            ["Version {0} is ready to install."] = "الإصدار {0} جاهز للتثبيت.",
            ["Skip This Version"] = "تخطي هذا الإصدار",
            ["Later"] = "لاحقًا",
            ["Update Now"] = "التحديث الآن",
            ["Downloading…"] = "جارٍ التنزيل…",
            ["Download failed."] = "فشل التنزيل.",
            ["Couldn't check for updates. Please try again later."] = "تعذر التحقق من التحديثات. حاول مرة أخرى لاحقًا.",
            ["You're up to date (v{0})."] = "لديك أحدث إصدار (v{0}).",
            ["The download is damaged. Please try again."] = "التنزيل تالف. حاول مرة أخرى.",
            ["Couldn't prepare the update."] = "تعذر تجهيز التحديث.",
            ["Show/Hide"] = "إظهار/إخفاء",
            ["Click-Through (Ctrl+Alt+C)"] = "النقر عبر (Ctrl+Alt+C)",
            ["24-hour"] = "24 ساعة",
            ["Show Seconds"] = "إظهار الثواني",
            ["Show Day of Week"] = "إظهار يوم الأسبوع",
            ["Adaptive Color"] = "لون تكيفي",
            ["Clock Language"] = "لغة الساعة",
            ["System Default"] = "افتراضي النظام",
            ["Reset Position"] = "إعادة تعيين الموضع",
            ["Quit"] = "إنهاء",
            ["Created by"] = "من إنشاء",
            ["Lap {0}"] = "لفة {0}",
            ["Timer Finished"] = "انتهى المؤقت",
            ["Your countdown timer has reached zero."] = "وصل المؤقت إلى الصفر.",
        },
        ["hi"] = new()
        {
            ["Settings…"] = "सेटिंग्स…",
            ["Floating Clock Overlay Settings"] = "Floating Clock Overlay सेटिंग्स",
            ["CLOCK"] = "घड़ी",
            ["WINDOW"] = "विंडो",
            ["GENERAL"] = "सामान्य",
            ["Show Overlay"] = "घड़ी दिखाएं",
            ["Switches the text between white and black to match what's behind the clock"] = "घड़ी के पीछे के हिसाब से टेक्स्ट सफ़ेद या काला करता है",
            ["Quit Floating Clock Overlay"] = "Floating Clock Overlay बंद करें",
            ["Check for Updates"] = "अपडेट जांचें",
            ["Automatically Check for Updates"] = "अपडेट अपने-आप जांचें",
            ["Update available"] = "अपडेट उपलब्ध है",
            ["Version {0} is ready to install."] = "संस्करण {0} इंस्टॉल के लिए तैयार है।",
            ["Skip This Version"] = "यह संस्करण छोड़ें",
            ["Later"] = "बाद में",
            ["Update Now"] = "अभी अपडेट करें",
            ["Downloading…"] = "डाउनलोड हो रहा है…",
            ["Download failed."] = "डाउनलोड विफल रहा।",
            ["Couldn't check for updates. Please try again later."] = "अपडेट जांच नहीं हो सकी। बाद में फिर कोशिश करें।",
            ["You're up to date (v{0})."] = "आपके पास नवीनतम संस्करण है (v{0})।",
            ["The download is damaged. Please try again."] = "डाउनलोड खराब है। फिर से कोशिश करें।",
            ["Couldn't prepare the update."] = "अपडेट तैयार नहीं हो सका।",
            ["Show/Hide"] = "दिखाएं/छुपाएं",
            ["Click-Through (Ctrl+Alt+C)"] = "क्लिक-थ्रू (Ctrl+Alt+C)",
            ["24-hour"] = "24 घंटे",
            ["Show Seconds"] = "सेकंड दिखाएं",
            ["Show Day of Week"] = "सप्ताह का दिन दिखाएं",
            ["Adaptive Color"] = "अनुकूली रंग",
            ["Clock Language"] = "घड़ी की भाषा",
            ["System Default"] = "सिस्टम डिफ़ॉल्ट",
            ["Reset Position"] = "स्थिति रीसेट करें",
            ["Quit"] = "बंद करें",
            ["Created by"] = "निर्माता",
            ["Lap {0}"] = "लैप {0}",
            ["Timer Finished"] = "टाइमर समाप्त",
            ["Your countdown timer has reached zero."] = "आपका टाइमर शून्य पर पहुंच गया है।",
        },
    };

    public static string T(string key)
    {
        var lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (Table.TryGetValue(lang, out var d) && d.TryGetValue(key, out var v)) return v;
        if (MacStrings(lang).TryGetValue(key, out var m)) return m;
        return key;
    }

    // The Mac app's Localizable.strings files are embedded at build time, so both
    // apps share one set of translations for the settings they have in common.
    private static readonly Dictionary<string, Dictionary<string, string>> MacCache = new();
    private static readonly Regex Entry = new(@"^\s*""((?:[^""\\]|\\.)*)""\s*=\s*""((?:[^""\\]|\\.)*)""\s*;", RegexOptions.Multiline);

    private static Dictionary<string, string> MacStrings(string lang)
    {
        if (MacCache.TryGetValue(lang, out var cached)) return cached;
        var map = new Dictionary<string, string>();
        try
        {
            using var stream = typeof(Strings).Assembly.GetManifestResourceStream($"Strings.{lang}.strings");
            if (stream != null)
            {
                using var reader = new StreamReader(stream, Encoding.UTF8);
                foreach (Match m in Entry.Matches(reader.ReadToEnd()))
                    map[Unescape(m.Groups[1].Value)] = Unescape(m.Groups[2].Value);
            }
        }
        catch { }
        return MacCache[lang] = map;
    }

    private static string Unescape(string s) => s.Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\\\", "\\");
}
