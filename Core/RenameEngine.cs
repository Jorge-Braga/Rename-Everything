using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RenomearTudo.Core;

public enum CaseTransformMode
{
    AllLower,
    AllUpper,
    SentenceCase,
    TitleCase,
    TitleCaseExceptPrepositions
}

public enum InsertPositionMode
{
    Prefix,
    Suffix,
    SpecificPosition
}

public enum InsertContentMode
{
    CustomText,
    CurrentDateLong,      // dd-MM-yyyy
    CurrentDateShort,     // dd-MM-yy
    CurrentDateTime,      // dd-MM-yyyy_HH-mm
    FileDate              // dd-MM-yyyy
}

public enum DeleteStartMode
{
    SpecificPosition,
    PositionOfChar
}

public enum DeleteEndMode
{
    UntilEnd,
    SpecificPosition,
    PositionOfChar
}

public enum DeleteSpecialMode
{
    AllSpaces,
    DuplicateSpaces,
    Accents,
    Digits
}

public enum Mp3ApplyMode
{
    ReplaceFullName,
    InsertAtStart,
    InsertAtEnd
}

public sealed record DiskRenamePair(string OldFullPath, string NewFullPath);

public sealed class BatchRenameResult
{
    public int TotalChanged { get; set; }
    public int Succeeded { get; set; }
    public List<string> Errors { get; } = new();
    public List<DiskRenamePair> AppliedPairs { get; } = new();
}

public static class RenameEngine
{
    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

    public static HashSet<string> LoadStopList(string? baseDir = null)
    {
        var defaults = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "an", "as", "até", "a", "da", "das", "de", "do", "dos",
            "em", "in", "o", "of", "on", "os", "para", "the",
            "um", "uma", "umas", "uns"
        };

        string path = Path.Combine(baseDir ?? AppContext.BaseDirectory, "stoplist.txt");
        if (!File.Exists(path)) return defaults;

        try
        {
            var custom = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            byte[] raw = File.ReadAllBytes(path);
            string text;
            try { text = new UTF8Encoding(false, true).GetString(raw); }
            catch (DecoderFallbackException) { text = Encoding.Latin1.GetString(raw); }

            foreach (string line in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                    custom.Add(trimmed);
            }
            return custom.Count > 0 ? custom : defaults;
        }
        catch
        {
            return defaults;
        }
    }

    // ==================== ABA: SUBSTITUIR ====================

    public static int ReplaceText(
        IList<FileItem> items,
        string find,
        string replaceWith,
        bool caseSensitive,
        bool firstOnly)
    {
        if (string.IsNullOrEmpty(find)) return 0;

        int affected = 0;
        var cmp = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        foreach (var item in items)
        {
            string src = item.NewName;
            string dst;

            if (firstOnly)
            {
                int idx = src.IndexOf(find, cmp);
                dst = idx >= 0
                    ? string.Concat(src.AsSpan(0, idx), replaceWith, src.AsSpan(idx + find.Length))
                    : src;
            }
            else
            {
                dst = src.Replace(find, replaceWith, cmp);
            }

            if (!string.Equals(src, dst, StringComparison.Ordinal))
            {
                item.NewName = dst;
                affected++;
            }
        }
        return affected;
    }

    public static int ChangeExtension(IList<FileItem> items, string newExt)
    {
        string clean = newExt.Trim().TrimStart('.');
        int affected = 0;
        foreach (var item in items)
        {
            if (!string.Equals(item.NewExtension, clean, StringComparison.Ordinal))
            {
                item.NewExtension = clean;
                affected++;
            }
        }
        return affected;
    }

    public static int ReplaceInExtension(IList<FileItem> items, string find, string replaceWith)
    {
        if (string.IsNullOrEmpty(find)) return 0;
        int affected = 0;
        foreach (var item in items)
        {
            string src = item.NewExtension;
            string dst = src.Replace(find, replaceWith, StringComparison.OrdinalIgnoreCase);
            if (!string.Equals(src, dst, StringComparison.Ordinal))
            {
                item.NewExtension = dst;
                affected++;
            }
        }
        return affected;
    }

    public static int ReplaceCharAt(IList<FileItem> items, int pos1Based, string replacement)
    {
        if (pos1Based < 1) return 0;
        int idx = pos1Based - 1;
        int affected = 0;

        foreach (var item in items)
        {
            if (idx < item.NewName.Length)
            {
                string dst = string.Concat(
                    item.NewName.AsSpan(0, idx),
                    replacement,
                    item.NewName.AsSpan(idx + 1));
                if (!string.Equals(item.NewName, dst, StringComparison.Ordinal))
                {
                    item.NewName = dst;
                    affected++;
                }
            }
        }
        return affected;
    }

    public static int FindAndReplaceCharAt(IList<FileItem> items, int pos1Based, string findChar, string replacement)
    {
        if (pos1Based < 1 || string.IsNullOrEmpty(findChar)) return 0;
        int idx = pos1Based - 1;
        char target = findChar[0];
        int affected = 0;

        foreach (var item in items)
        {
            if (idx < item.NewName.Length && item.NewName[idx] == target)
            {
                string dst = string.Concat(
                    item.NewName.AsSpan(0, idx),
                    replacement,
                    item.NewName.AsSpan(idx + 1));
                if (!string.Equals(item.NewName, dst, StringComparison.Ordinal))
                {
                    item.NewName = dst;
                    affected++;
                }
            }
        }
        return affected;
    }

    public static int ChangeCase(IList<FileItem> items, CaseTransformMode mode, HashSet<string> stopList)
    {
        var culture = CultureInfo.CurrentCulture;
        int affected = 0;

        foreach (var item in items)
        {
            string src = item.NewName;
            string dst = mode switch
            {
                CaseTransformMode.AllLower => src.ToLower(culture),
                CaseTransformMode.AllUpper => src.ToUpper(culture),
                CaseTransformMode.SentenceCase => ToSentenceCase(src, culture),
                CaseTransformMode.TitleCase => ToTitleCase(src, culture, null),
                CaseTransformMode.TitleCaseExceptPrepositions => ToTitleCase(src, culture, stopList),
                _ => src
            };

            if (!string.Equals(src, dst, StringComparison.Ordinal))
            {
                item.NewName = dst;
                affected++;
            }
        }
        return affected;
    }

    private static string ToSentenceCase(string s, CultureInfo culture)
    {
        if (string.IsNullOrEmpty(s)) return s;
        string lower = s.ToLower(culture);
        var chars = lower.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (char.IsLetter(chars[i]))
            {
                chars[i] = char.ToUpper(chars[i], culture);
                break;
            }
        }
        return new string(chars);
    }

    private static string ToTitleCase(string s, CultureInfo culture, HashSet<string>? stopList)
    {
        if (string.IsNullOrEmpty(s)) return s;
        string lower = s.ToLower(culture);
        bool firstWord = true;

        return Regex.Replace(lower, @"[\p{L}\p{N}]+", m =>
        {
            string word = m.Value;
            bool isStop = !firstWord && stopList != null && stopList.Contains(word);
            firstWord = false;
            if (isStop) return word;
            return char.ToUpper(word[0], culture) + word[1..];
        });
    }

    // ==================== ABA: INSERIR ====================

    public static int InsertText(
        IList<FileItem> items,
        InsertPositionMode positionMode,
        int pos1Based,
        InsertContentMode contentMode,
        string customText,
        DateTime? nowOverride = null)
    {
        DateTime now = nowOverride ?? DateTime.Now;
        int affected = 0;

        foreach (var item in items)
        {
            string insert = contentMode switch
            {
                InsertContentMode.CustomText => customText,
                InsertContentMode.CurrentDateLong => now.ToString("dd-MM-yyyy"),
                InsertContentMode.CurrentDateShort => now.ToString("dd-MM-yy"),
                InsertContentMode.CurrentDateTime => now.ToString("dd-MM-yyyy_HH-mm"),
                InsertContentMode.FileDate => item.LastWriteTime.ToString("dd-MM-yyyy"),
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(insert)) continue;

            string src = item.NewName;
            string dst = positionMode switch
            {
                InsertPositionMode.Prefix => insert + src,
                InsertPositionMode.Suffix => src + insert,
                InsertPositionMode.SpecificPosition => InsertAt1Based(src, pos1Based, insert),
                _ => src
            };

            if (!string.Equals(src, dst, StringComparison.Ordinal))
            {
                item.NewName = dst;
                affected++;
            }
        }
        return affected;
    }

    private static string InsertAt1Based(string src, int pos1Based, string insert)
    {
        int idx = Math.Clamp(pos1Based - 1, 0, src.Length);
        return src.Insert(idx, insert);
    }

    // ==================== ABA: ELIMINAR ====================

    public static int DeleteSubsequence(
        IList<FileItem> items,
        DeleteStartMode startMode,
        int startPos1Based,
        string startChar,
        DeleteEndMode endMode,
        int endPos1Based,
        string endChar)
    {
        int affected = 0;

        foreach (var item in items)
        {
            string src = item.NewName;
            if (string.IsNullOrEmpty(src)) continue;

            int startIdx;
            if (startMode == DeleteStartMode.SpecificPosition)
            {
                startIdx = startPos1Based - 1;
            }
            else
            {
                if (string.IsNullOrEmpty(startChar)) continue;
                startIdx = src.IndexOf(startChar[0]);
                if (startIdx < 0) continue;
            }

            if (startIdx < 0 || startIdx >= src.Length) continue;

            int endIdx; // inclusive index of last char to remove
            if (endMode == DeleteEndMode.UntilEnd)
            {
                endIdx = src.Length - 1;
            }
            else if (endMode == DeleteEndMode.SpecificPosition)
            {
                endIdx = Math.Min(endPos1Based - 1, src.Length - 1);
            }
            else
            {
                if (string.IsNullOrEmpty(endChar)) continue;
                endIdx = src.IndexOf(endChar[0], startIdx);
                if (endIdx < 0) continue;
            }

            if (endIdx < startIdx) continue;

            string dst = src.Remove(startIdx, endIdx - startIdx + 1);
            if (!string.Equals(src, dst, StringComparison.Ordinal))
            {
                item.NewName = dst;
                affected++;
            }
        }
        return affected;
    }

    public static int DeleteSpecial(IList<FileItem> items, DeleteSpecialMode mode)
    {
        int affected = 0;

        foreach (var item in items)
        {
            string src = item.NewName;
            string dst = mode switch
            {
                DeleteSpecialMode.AllSpaces => src.Replace(" ", string.Empty),
                DeleteSpecialMode.DuplicateSpaces => Regex.Replace(src, @" {2,}", " "),
                DeleteSpecialMode.Accents => RemoveAccents(src),
                DeleteSpecialMode.Digits => Regex.Replace(src, @"\d+", string.Empty),
                _ => src
            };

            if (!string.Equals(src, dst, StringComparison.Ordinal))
            {
                item.NewName = dst;
                affected++;
            }
        }
        return affected;
    }

    public static string RemoveAccents(string input)
    {
        string normalized = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    // ==================== ABA: PADRÃO INDEXADO ====================

    public static int ApplyIndexedPattern(
        IList<FileItem> items,
        int minDigits,
        int startAt,
        int increment,
        string prefix,
        string suffix)
    {
        int affected = 0;
        int current = startAt;
        string fmt = "D" + Math.Clamp(minDigits, 1, 10);

        foreach (var item in items)
        {
            string numStr = current.ToString(fmt, CultureInfo.InvariantCulture);
            string pre = ReplaceTagIgnoreCase(prefix, "<atual>", item.NewName);
            string suf = ReplaceTagIgnoreCase(suffix, "<atual>", item.NewName);
            string dst = pre + numStr + suf;

            if (!string.Equals(item.NewName, dst, StringComparison.Ordinal))
            {
                item.NewName = dst;
                affected++;
            }
            current += increment;
        }
        return affected;
    }

    // ==================== ABA: MP3 (ID3 v1 & v2) ====================

    private static readonly string[] Mp3TagNames =
    {
        "Titulo", "Artista", "Album", "Genero", "Ano", "Comentario", "Numero"
    };

    public static int ApplyMp3Pattern(
        IList<FileItem> items,
        string pattern,
        bool requireAllTags,
        bool replaceMissingWithText,
        string missingReplacement,
        Mp3ApplyMode applyMode)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return 0;

        // Detect which tags are referenced in pattern
        var usedTags = Mp3TagNames
            .Where(t => pattern.Contains($"<{t}>", StringComparison.OrdinalIgnoreCase))
            .ToList();

        int affected = 0;

        foreach (var item in items)
        {
            if (!item.OriginalExtension.Equals("mp3", StringComparison.OrdinalIgnoreCase) &&
                !item.NewExtension.Equals("mp3", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var tags = item.GetId3Tags();

            int presentCount = 0;
            foreach (string tagName in usedTags)
            {
                if (!string.IsNullOrWhiteSpace(tags.GetTag(tagName)))
                    presentCount++;
            }

            if (usedTags.Count > 0)
            {
                if (requireAllTags && presentCount < usedTags.Count) continue;
                if (!requireAllTags && presentCount == 0) continue;
            }

            string built = pattern;
            foreach (string tagName in Mp3TagNames)
            {
                string val = tags.GetTag(tagName).Trim();
                if (string.IsNullOrEmpty(val))
                    val = replaceMissingWithText ? missingReplacement : string.Empty;

                built = ReplaceTagIgnoreCase(built, $"<{tagName}>", SanitizeFileNamePart(val));
            }

            built = SanitizeFileNamePart(built).Trim();
            if (string.IsNullOrEmpty(built)) continue;

            string dst = applyMode switch
            {
                Mp3ApplyMode.ReplaceFullName => built,
                Mp3ApplyMode.InsertAtStart => built + item.NewName,
                Mp3ApplyMode.InsertAtEnd => item.NewName + built,
                _ => built
            };

            if (!string.Equals(item.NewName, dst, StringComparison.Ordinal))
            {
                item.NewName = dst;
                affected++;
            }
        }
        return affected;
    }

    public static string SanitizeFileNamePart(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var sb = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (Array.IndexOf(InvalidFileNameChars, c) < 0)
                sb.Append(c);
        }
        return sb.ToString();
    }

    // ==================== ABA: EXPRESSÕES REGULARES ====================

    public static int ApplyRegex(
        IList<FileItem> items,
        string pattern,
        string replacement,
        bool firstOnly,
        bool shortestMatch,
        bool keepUnmatched,
        bool caseSensitive)
    {
        var regex = BoostRegexEngine.Compile(pattern, caseSensitive, shortestMatch);
        int affected = 0;

        foreach (var item in items)
        {
            string src = item.NewName;
            string dst = BoostRegexEngine.Replace(src, regex, replacement, firstOnly, keepUnmatched);
            if (!string.Equals(src, dst, StringComparison.Ordinal))
            {
                item.NewName = dst;
                affected++;
            }
        }
        return affected;
    }

    // ==================== VALIDAÇÃO E EXECUÇÃO SEGURA EM DISCO ====================

    public static HashSet<int> FindConflictIndices(IList<FileItem> items)
    {
        var conflicts = new HashSet<int>();
        var byTarget = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].HasInvalidName)
                conflicts.Add(i);

            string target = items[i].NewFullPath;
            if (!byTarget.TryGetValue(target, out var list))
            {
                list = new List<int>();
                byTarget[target] = list;
            }
            list.Add(i);
        }

        foreach (var kv in byTarget)
        {
            if (kv.Value.Count > 1)
            {
                foreach (int idx in kv.Value)
                    conflicts.Add(idx);
            }
        }

        return conflicts;
    }

    /// <summary>
    /// Executa a renomeação em lote de forma segura em duas fases para suportar
    /// alterações apenas de maiúsculas/minúsculas no NTFS e trocas cíclicas (ex: 1->2, 2->1).
    /// </summary>
    public static BatchRenameResult ExecuteBatchRename(
        IList<FileItem> items,
        IProgress<(int Done, int Total)>? progress = null)
    {
        var result = new BatchRenameResult();
        var toRename = items.Where(i => i.HasChanged).ToList();
        result.TotalChanged = toRename.Count;
        if (toRename.Count == 0) return result;

        // Build set of source paths participating in this batch
        var sourceSet = new HashSet<string>(
            toRename.Select(i => i.FullPath),
            StringComparer.OrdinalIgnoreCase);

        // Phase 1: move items whose destination is another item's source (or case-only self rename) to temp paths
        var staged = new List<(FileItem Item, string CurrentPath, string FinalPath, bool UsedTemp)>();
        var targetClaimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in toRename)
        {
            if (item.HasInvalidName)
            {
                result.Errors.Add($"{item.OriginalFileName} -> Nome inválido: \"{item.NewFileName}\"");
                continue;
            }

            if (!File.Exists(item.FullPath))
            {
                result.Errors.Add($"{item.OriginalFileName} -> Arquivo original não encontrado.");
                continue;
            }

            string finalPath = item.NewFullPath;
            if (!targetClaimed.Add(finalPath))
            {
                result.Errors.Add($"{item.OriginalFileName} -> Conflito de destino duplicado: \"{item.NewFileName}\"");
                continue;
            }

            bool isCaseOnlySameFile = string.Equals(item.FullPath, finalPath, StringComparison.OrdinalIgnoreCase);
            bool collidesWithOtherSource = !isCaseOnlySameFile && sourceSet.Contains(finalPath);

            if (!isCaseOnlySameFile && !collidesWithOtherSource && File.Exists(finalPath))
            {
                result.Errors.Add($"{item.OriginalFileName} -> Já existe um arquivo chamado \"{item.NewFileName}\".");
                continue;
            }

            if (isCaseOnlySameFile || collidesWithOtherSource)
            {
                string tempPath = Path.Combine(item.Directory, $".__rt_tmp_{Guid.NewGuid():N}");
                try
                {
                    File.Move(item.FullPath, tempPath);
                    staged.Add((item, tempPath, finalPath, true));
                }
                catch (Exception ex)
                {
                    result.Errors.Add($"{item.OriginalFileName} -> {ex.Message}");
                }
            }
            else
            {
                staged.Add((item, item.FullPath, finalPath, false));
            }
        }

        // Phase 2: move every staged item to its final destination
        int done = 0;
        int total = staged.Count;
        foreach (var entry in staged)
        {
            string oldFullPath = entry.Item.FullPath;
            try
            {
                if (File.Exists(entry.FinalPath))
                {
                    // Rollback temp if needed
                    if (entry.UsedTemp && File.Exists(entry.CurrentPath))
                        File.Move(entry.CurrentPath, oldFullPath);
                    result.Errors.Add($"{entry.Item.OriginalFileName} -> Destino já existe: \"{entry.Item.NewFileName}\".");
                }
                else
                {
                    File.Move(entry.CurrentPath, entry.FinalPath);
                    entry.Item.CommitNewPath(entry.FinalPath);
                    result.Succeeded++;
                    result.AppliedPairs.Add(new DiskRenamePair(oldFullPath, entry.FinalPath));
                }
            }
            catch (Exception ex)
            {
                if (entry.UsedTemp && File.Exists(entry.CurrentPath) && !File.Exists(oldFullPath))
                {
                    try { File.Move(entry.CurrentPath, oldFullPath); } catch { }
                }
                result.Errors.Add($"{entry.Item.OriginalFileName} -> {ex.Message}");
            }

            done++;
            progress?.Report((done, total));
        }

        return result;
    }

    public static BatchRenameResult UndoDiskRename(
        IReadOnlyList<DiskRenamePair> pairs,
        IList<FileItem> currentItems)
    {
        var result = new BatchRenameResult { TotalChanged = pairs.Count };
        if (pairs.Count == 0) return result;

        var byCurrentPath = currentItems.ToDictionary(
            i => i.FullPath,
            StringComparer.OrdinalIgnoreCase);

        // Two-phase reverse rename
        var staged = new List<(DiskRenamePair Pair, string TempPath)>();
        foreach (var p in pairs)
        {
            if (!File.Exists(p.NewFullPath))
            {
                result.Errors.Add($"{Path.GetFileName(p.NewFullPath)} -> Arquivo não encontrado para desfazer.");
                continue;
            }
            string dir = Path.GetDirectoryName(p.NewFullPath) ?? string.Empty;
            string tmp = Path.Combine(dir, $".__rt_undo_{Guid.NewGuid():N}");
            try
            {
                File.Move(p.NewFullPath, tmp);
                staged.Add((p, tmp));
            }
            catch (Exception ex)
            {
                result.Errors.Add($"{Path.GetFileName(p.NewFullPath)} -> {ex.Message}");
            }
        }

        foreach (var (p, tmp) in staged)
        {
            try
            {
                File.Move(tmp, p.OldFullPath);
                if (byCurrentPath.TryGetValue(p.NewFullPath, out var item))
                    item.CommitNewPath(p.OldFullPath);
                result.Succeeded++;
            }
            catch (Exception ex)
            {
                try { File.Move(tmp, p.NewFullPath); } catch { }
                result.Errors.Add($"{Path.GetFileName(p.NewFullPath)} -> {ex.Message}");
            }
        }

        return result;
    }

    private static string ReplaceTagIgnoreCase(string source, string tag, string value) =>
        source.Replace(tag, value, StringComparison.OrdinalIgnoreCase);
}
