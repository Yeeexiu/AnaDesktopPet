using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AnaDesktopPet
{
    internal static class Ui
    {
        internal static readonly string[] Codes = { "system", "zh-Hans", "zh-Hant", "en", "ja", "ko" };
        internal static readonly string[] Names = { "跟随系统 / System", "简体中文", "繁體中文", "English", "日本語", "한국어" };
        private static readonly Lazy<Dictionary<string, string[]>> Dictionary = new Lazy<Dictionary<string, string[]>>(Load);
        private static string language = "zh-Hans";

        internal static string Normalize(string value) { return Array.IndexOf(Codes, value) < 0 ? Codes[0] : value; }

        internal static void Set(string value)
        {
            language = Normalize(value);
            if (language != "system") return;
            string culture = CultureInfo.CurrentUICulture.Name;
            if (culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                language = Regex.IsMatch(culture, "Hant|TW|HK|MO", RegexOptions.IgnoreCase) ? "zh-Hant" : "zh-Hans";
            else if (culture.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) language = "ja";
            else if (culture.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) language = "ko";
            else language = "en";
        }

        internal static string T(string value)
        {
            if (language == "zh-Hans" || String.IsNullOrEmpty(value)) return value;
            if (language == "zh-Hant")
            {
                var converted = new StringBuilder(value.Length * 2);
                return LCMapString(0x0804, 0x04000000, value, value.Length, converted, converted.Capacity) == 0
                    ? value : converted.ToString().Replace("設置", "設定").Replace("默認", "預設").Replace("托盤", "系統匣");
            }
            string[] values;
            return Dictionary.Value.TryGetValue(value, out values) ? values[language == "ja" ? 2 : language == "ko" ? 3 : 1] : value;
        }

        private static Dictionary<string, string[]> Load()
        {
            var result = new Dictionary<string, string[]>();
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Translations.txt")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] cells = line.Split('|');
                    if (cells.Length == 4) result[cells[0]] = cells;
                }
            }
            return result;
        }

        [DllImport("kernel32.dll", EntryPoint = "LCMapStringW", CharSet = CharSet.Unicode)]
        private static extern int LCMapString(int locale, int flags, string input, int length, StringBuilder output, int capacity);
    }

    internal static class ReleaseUpdates
    {
        internal static readonly Version Current = new Version(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));

        internal static string PublishedRepository
        {
            get
            {
                using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("UpdateRepository.txt")))
                    return Repository(reader.ReadToEnd());
            }
        }

        internal static string Repository(string value)
        {
            string input = (value ?? "").Trim();
            input = Regex.Replace(input, @"^https://github\.com/", "", RegexOptions.IgnoreCase).TrimEnd('/');
            if (input.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) input = input.Substring(0, input.Length - 4);
            return Regex.IsMatch(input, @"^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}$") && !input.EndsWith("/.") && !input.EndsWith("/..") ? input : null;
        }

        internal static Version ReadRelease(string json)
        {
            var decoded = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            object tag;
            return decoded != null && decoded.TryGetValue("tag_name", out tag) ? ParseTag(Convert.ToString(tag)) : null;
        }

        internal static Version ReadReleasePage(Uri address)
        {
            if (!String.Equals(address.Host, "github.com", StringComparison.OrdinalIgnoreCase)) return null;
            var match = Regex.Match(address.AbsolutePath, @"^/[^/]+/[^/]+/releases/tag/([^/]+)/?$");
            return match.Success ? ParseTag(Uri.UnescapeDataString(match.Groups[1].Value)) : null;
        }

        private static Version ParseTag(string tag)
        {
            Version parsed;
            if (String.IsNullOrWhiteSpace(tag) || !Version.TryParse(tag.TrimStart('v', 'V'), out parsed) || parsed.Build < 0)
                return null;
            return new Version(parsed.Major, parsed.Minor, parsed.Build);
        }

        internal static Version Check(string repository)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + repository + "/releases/latest");
            request.Timeout = 8000;
            request.ReadWriteTimeout = 8000;
            request.UserAgent = "AnaDesktopPet/" + Current;
            request.Accept = "application/vnd.github+json";
            try
            {
                using (var response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                    return ReadRelease(reader.ReadToEnd());
            }
            catch (WebException error)
            {
                var rejected = error.Response as HttpWebResponse;
                if (rejected == null || ((int)rejected.StatusCode != 403 && (int)rejected.StatusCode != 429)) throw;
                rejected.Dispose();
                var page = (HttpWebRequest)WebRequest.Create("https://github.com/" + repository + "/releases/latest");
                page.Method = "HEAD";
                page.UserAgent = request.UserAgent;
                page.Timeout = 8000;
                using (var response = page.GetResponse())
                    return ReadReleasePage(response.ResponseUri);
            }
        }
    }
}





