using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CashEngine.Persistence
{
    /// <summary>
    /// Generic line-based save format. Sections are delimited by headers like
    /// "#SectionId". Inside a section each line is "key=value" with values
    /// escaped (\n -> \\n, \r -> \\r, = -> \e, \ -> \b). Round-trip safe and
    /// diff-friendly. No Unity, no JSON dependency.
    /// </summary>
    public static class LineBasedSerializer
    {
        public const char SectionPrefix = '#';
        public const char CommentPrefix = ';';

        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
            var sb = new StringBuilder(value.Length + 8);
            foreach (var c in value)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\b"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '=':  sb.Append("\\e"); break;
                    default:   sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        public static string Unescape(string value)
        {
            if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\' && i + 1 < value.Length)
                {
                    char n = value[++i];
                    switch (n)
                    {
                        case 'b': sb.Append('\\'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'e': sb.Append('='); break;
                        default: sb.Append(n); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Kv(string key, object value)
        {
            string s = value is IFormattable f
                ? f.ToString(null, CultureInfo.InvariantCulture)
                : Convert.ToString(value, CultureInfo.InvariantCulture);
            return key + "=" + Escape(s ?? string.Empty);
        }

        public static bool TryParseKv(string line, out string key, out string value)
        {
            key = null; value = null;
            if (string.IsNullOrEmpty(line)) return false;
            int idx = line.IndexOf('=');
            if (idx <= 0) return false;
            key = line.Substring(0, idx);
            value = Unescape(line.Substring(idx + 1));
            return true;
        }

        /// <summary>Split a whole document into sections keyed by header name.</summary>
        public static Dictionary<string, List<string>> SplitSections(IEnumerable<string> lines)
        {
            var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            List<string> current = null;
            foreach (var raw in lines)
            {
                if (raw == null) continue;
                var line = raw.TrimEnd('\r', '\n');
                if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    var name = line.Substring(1).Trim();
                    if (name.Length == 0) { current = null; continue; }
                    current = new List<string>();
                    result[name] = current;
                }
                else if (line.StartsWith(";", StringComparison.Ordinal))
                {
                    // comment
                }
                else if (current != null && line.Length > 0)
                {
                    current.Add(line);
                }
            }
            return result;
        }

        public static void AppendSection(StringBuilder sb, string id, IReadOnlyList<string> bodyLines)
        {
            sb.Append(SectionPrefix).Append(id).Append('\n');
            if (bodyLines != null)
                foreach (var l in bodyLines)
                    sb.Append(l).Append('\n');
        }
    }
}
