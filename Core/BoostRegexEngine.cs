using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace RenameEverything.Core;

public sealed class RegexTemplate
{
    public string Name { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string Expressao { get; set; } = string.Empty;
    public string SubstituirPor { get; set; } = string.Empty;
    public bool LocalizarApenasPrimeira { get; set; }
    public bool LocalizarMenorOcorrencia { get; set; }
    public bool ManterRestoInalterado { get; set; } = true;
    public bool CaseSensitive { get; set; }
    public string Descricao { get; set; } = string.Empty;

    public static RegexTemplate LoadFromFile(string path)
    {
        var tpl = new RegexTemplate
        {
            Name = Path.GetFileNameWithoutExtension(path),
            FilePath = path
        };

        byte[] raw = File.ReadAllBytes(path);
        string content = DecodeSmart(raw);

        foreach (string rawLine in content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
        {
            if (string.IsNullOrWhiteSpace(rawLine) || rawLine.TrimStart().StartsWith('['))
                continue;
            int eq = rawLine.IndexOf('=');
            if (eq <= 0) continue;

            string key = rawLine[..eq].Trim();
            string val = rawLine[(eq + 1)..].Trim();

            switch (key)
            {
                case "Expressao": tpl.Expressao = val; break;
                case "SubstituirPor": tpl.SubstituirPor = val; break;
                case "LocalizarApenasPrimeira": tpl.LocalizarApenasPrimeira = val == "1"; break;
                case "LocalizarMenorOcorrencia": tpl.LocalizarMenorOcorrencia = val == "1"; break;
                case "ManterRestoInalterado": tpl.ManterRestoInalterado = val != "0"; break;
                case "CaseSensitive": tpl.CaseSensitive = val == "1"; break;
                case "Descricao": tpl.Descricao = val; break;
            }
        }
        return tpl;
    }

    public void SaveToFile(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("[Expressao Regular]");
        sb.AppendLine($"Expressao={Expressao}");
        sb.AppendLine($"SubstituirPor={SubstituirPor}");
        sb.AppendLine($"LocalizarApenasPrimeira={(LocalizarApenasPrimeira ? 1 : 0)}");
        sb.AppendLine($"LocalizarMenorOcorrencia={(LocalizarMenorOcorrencia ? 1 : 0)}");
        sb.AppendLine($"ManterRestoInalterado={(ManterRestoInalterado ? 1 : 0)}");
        sb.AppendLine($"CaseSensitive={(CaseSensitive ? 1 : 0)}");
        sb.AppendLine($"Descricao={Descricao}");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static string DecodeSmart(byte[] bytes)
    {
        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
    }
}

public static class BoostRegexEngine
{
    public static Regex Compile(string pattern, bool caseSensitive, bool shortestMatch)
    {
        string converted = ConvertPattern(pattern, shortestMatch);
        var opts = RegexOptions.CultureInvariant;
        if (!caseSensitive) opts |= RegexOptions.IgnoreCase;
        return new Regex(converted, opts, TimeSpan.FromSeconds(2));
    }

    public static string Replace(string input, Regex regex, string replacementFormat, bool firstOnly, bool keepUnmatched)
    {
        if (keepUnmatched)
        {
            return regex.Replace(
                input,
                m => EvaluateBoostFormat(replacementFormat, m),
                firstOnly ? 1 : int.MaxValue);
        }

        var sb = new StringBuilder();
        var matches = regex.Matches(input);
        int limit = firstOnly ? Math.Min(1, matches.Count) : matches.Count;
        for (int i = 0; i < limit; i++)
            sb.Append(EvaluateBoostFormat(replacementFormat, matches[i]));
        return sb.ToString();
    }

    private static string ConvertPattern(string pattern, bool shortestMatch)
    {
        var sb = new StringBuilder(pattern.Length + 16);
        bool inCharClass = false;

        for (int i = 0; i < pattern.Length; i++)
        {
            char c = pattern[i];

            if (c == '\\' && i + 1 < pattern.Length)
            {
                char next = pattern[i + 1];
                if (!inCharClass && next == '<') { sb.Append(@"(?<!\w)(?=\w)"); i++; continue; }
                if (!inCharClass && next == '>') { sb.Append(@"(?<=\w)(?!\w)"); i++; continue; }
                sb.Append(c);
                sb.Append(next);
                i++;
                continue;
            }

            if (c == '[' && !inCharClass) { inCharClass = true; sb.Append(c); continue; }
            if (c == ']' && inCharClass) { inCharClass = false; sb.Append(c); continue; }

            sb.Append(c);

            if (shortestMatch && !inCharClass)
            {
                bool isQ = c is '*' or '+';
                bool isOpt = c == '?' && sb.Length >= 2 && sb[^2] != '(' && sb[^2] != '*' && sb[^2] != '+' && sb[^2] != '?';
                bool isBrace = c == '}';
                if ((isQ || isOpt || isBrace) && !(i + 1 < pattern.Length && pattern[i + 1] == '?'))
                    sb.Append('?');
            }
        }
        return sb.ToString();
    }

    public static string EvaluateBoostFormat(string fmt, Match match)
    {
        int pos = 0;
        return EvalSegment(fmt, ref pos, match, null);
    }

    private static string EvalSegment(string fmt, ref int pos, Match match, char[]? stopChars)
    {
        var sb = new StringBuilder();
        while (pos < fmt.Length)
        {
            char c = fmt[pos];
            if (stopChars != null && Array.IndexOf(stopChars, c) >= 0) break;

            if (c == '\\' && pos + 1 < fmt.Length)
            {
                char next = fmt[pos + 1];
                if (char.IsDigit(next))
                {
                    int grp = next - '0';
                    if (grp < match.Groups.Count && match.Groups[grp].Success)
                        sb.Append(match.Groups[grp].Value);
                    pos += 2;
                    continue;
                }
                sb.Append(next switch { 't' => '\t', 'r' => '\r', 'n' => '\n', _ => next });
                pos += 2;
                continue;
            }

            if (c == '$' && pos + 1 < fmt.Length)
            {
                char next = fmt[pos + 1];
                if (next == '&') { sb.Append(match.Value); pos += 2; continue; }
                if (next == '$') { sb.Append('$'); pos += 2; continue; }
                if (next == '{')
                {
                    int close = fmt.IndexOf('}', pos + 2);
                    if (close > pos + 2 && int.TryParse(fmt[(pos + 2)..close], out int grpNum))
                    {
                        if (grpNum >= 0 && grpNum < match.Groups.Count && match.Groups[grpNum].Success)
                            sb.Append(match.Groups[grpNum].Value);
                        pos = close + 1;
                        continue;
                    }
                }
                if (char.IsDigit(next))
                {
                    int grp = next - '0';
                    if (grp < match.Groups.Count && match.Groups[grp].Success)
                        sb.Append(match.Groups[grp].Value);
                    pos += 2;
                    continue;
                }
            }

            if (c == '(')
            {
                pos++;
                string inner = EvalSegment(fmt, ref pos, match, new[] { ')' });
                if (pos < fmt.Length && fmt[pos] == ')') pos++;
                sb.Append(inner);
                continue;
            }

            if (c == '?' && pos + 1 < fmt.Length && (char.IsDigit(fmt[pos + 1]) || fmt[pos + 1] == '{'))
            {
                pos++;
                int grp = -1;
                if (fmt[pos] == '{')
                {
                    int close = fmt.IndexOf('}', pos + 1);
                    if (close > pos + 1 && int.TryParse(fmt[(pos + 1)..close], out grp))
                        pos = close + 1;
                }
                else
                {
                    grp = fmt[pos] - '0';
                    pos++;
                }

                bool matched = grp >= 0 && grp < match.Groups.Count && match.Groups[grp].Success;
                char[] trueStops = stopChars != null ? stopChars.Concat(new[] { ':' }).ToArray() : new[] { ':' };
                string trueVal = EvalSegment(fmt, ref pos, match, trueStops);
                string falseVal = string.Empty;
                if (pos < fmt.Length && fmt[pos] == ':')
                {
                    pos++;
                    falseVal = EvalSegment(fmt, ref pos, match, stopChars);
                }
                sb.Append(matched ? trueVal : falseVal);
                continue;
            }

            sb.Append(c);
            pos++;
        }
        return sb.ToString();
    }
}
