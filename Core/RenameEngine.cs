using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace RenameEverything.Core;

public enum CaseTransformMode
{
    None,
    AllLower,
    AllUpper,
    SentenceCase,
    TitleCase,
    TitleCaseExceptPrepositions
}

public enum InsertPositionMode { Prefix, Suffix, SpecificPosition }

public enum InsertContentMode
{
    CustomText,
    CurrentDateLong,
    CurrentDateShort,
    CurrentDateTime,
    FileDate
}

public enum DeleteStartMode { SpecificPosition, PositionOfChar }
public enum DeleteEndMode { UntilEnd, SpecificPosition, PositionOfChar }
public enum DeleteSpecialMode { None, AllSpaces, DuplicateSpaces, Accents, Digits, TrimEdges }
public enum TagApplyMode { ReplaceFullName, InsertAtStart, InsertAtEnd }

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
            "a", "as", "até", "com", "da", "das", "de", "do", "dos", "e", "em",
            "na", "nas", "no", "nos", "o", "os", "ou", "para", "por", "um", "uma", "umas", "uns",
            "an", "and", "in", "of", "on", "or", "the", "to"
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
                if (!string.IsNullOrEmpty(trimmed)) custom.Add(trimmed);
            }
            return custom.Count > 0 ? custom : defaults;
        }
        catch { return defaults; }
    }

    // ==================== SUBSTITUIR ====================

    public static void ReplaceText(IList<FileItem> items, string find, string replaceWith, bool caseSensitive, bool firstOnly)
    {
        if (string.IsNullOrEmpty(find)) return;
        var cmp = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        foreach (var item in items)
        {
            if (!item.IsSelected) continue;
            string src = item.NewName;
            if (firstOnly)
            {
                int idx = src.IndexOf(find, cmp);
                item.NewName = idx >= 0
                    ? string.Concat(src.AsSpan(0, idx), replaceWith, src.AsSpan(idx + find.Length))
                    : src;
            }
            else
            {
                item.NewName = src.Replace(find, replaceWith, cmp);
            }
        }
    }

    public static void ChangeExtension(IList<FileItem> items, string newExt)
    {
        string clean = newExt.Trim().TrimStart('.');
        if (string.IsNullOrEmpty(clean)) return;
        foreach (var item in items)
            if (item.IsSelected) item.NewExtension = clean;
    }

    public static void ReplaceInExtension(IList<FileItem> items, string find, string replaceWith)
    {
        if (string.IsNullOrEmpty(find)) return;
        foreach (var item in items)
            if (item.IsSelected)
                item.NewExtension = item.NewExtension.Replace(find, replaceWith, StringComparison.OrdinalIgnoreCase);
    }

    public static void ReplaceCharAt(IList<FileItem> items, int pos1Based, string replacement)
    {
        if (pos1Based < 1 || string.IsNullOrEmpty(replacement)) return;
        int idx = pos1Based - 1;
        foreach (var item in items)
        {
            if (item.IsSelected && idx < item.NewName.Length)
                item.NewName = string.Concat(item.NewName.AsSpan(0, idx), replacement, item.NewName.AsSpan(idx + 1));
        }
    }

    public static void FindAndReplaceCharAt(IList<FileItem> items, int pos1Based, string findChar, string replacement)
    {
        if (pos1Based < 1 || string.IsNullOrEmpty(findChar)) return;
        int idx = pos1Based - 1;
        char target = findChar[0];
        foreach (var item in items)
        {
            if (item.IsSelected && idx < item.NewName.Length && item.NewName[idx] == target)
                item.NewName = string.Concat(item.NewName.AsSpan(0, idx), replacement, item.NewName.AsSpan(idx + 1));
        }
    }

    public static void ChangeCase(IList<FileItem> items, CaseTransformMode mode, HashSet<string> stopList)
    {
        if (mode == CaseTransformMode.None) return;
        var culture = CultureInfo.CurrentCulture;
        foreach (var item in items)
        {
            if (!item.IsSelected) continue;
            string src = item.NewName;
            item.NewName = mode switch
            {
                CaseTransformMode.AllLower => src.ToLower(culture),
                CaseTransformMode.AllUpper => src.ToUpper(culture),
                CaseTransformMode.SentenceCase => ToSentenceCase(src, culture),
                CaseTransformMode.TitleCase => ToTitleCase(src, culture, null),
                CaseTransformMode.TitleCaseExceptPrepositions => ToTitleCase(src, culture, stopList),
                _ => src
            };
        }
    }

    private static string ToSentenceCase(string s, CultureInfo culture)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var chars = s.ToLower(culture).ToCharArray();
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
            return isStop ? word : char.ToUpper(word[0], culture) + word[1..];
        });
    }

    // ==================== INSERIR ====================

    public static void InsertText(
        IList<FileItem> items,
        InsertPositionMode positionMode,
        int pos1Based,
        InsertContentMode contentMode,
        string customText,
        DateTime? nowOverride = null)
    {
        DateTime now = nowOverride ?? DateTime.Now;
        foreach (var item in items)
        {
            if (!item.IsSelected) continue;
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
            item.NewName = positionMode switch
            {
                InsertPositionMode.Prefix => insert + src,
                InsertPositionMode.Suffix => src + insert,
                InsertPositionMode.SpecificPosition => src.Insert(Math.Clamp(pos1Based - 1, 0, src.Length), insert),
                _ => src
            };
        }
    }

    // ==================== ELIMINAR ====================

    public static void DeleteSubsequence(
        IList<FileItem> items,
        DeleteStartMode startMode, int startPos1Based, string startChar,
        DeleteEndMode endMode, int endPos1Based, string endChar)
    {
        if (startMode == DeleteStartMode.SpecificPosition && startPos1Based <= 0) return;
        if (endMode == DeleteEndMode.SpecificPosition && endPos1Based <= 0) return;

        foreach (var item in items)
        {
            if (!item.IsSelected || string.IsNullOrEmpty(item.NewName)) continue;
            string src = item.NewName;

            int startIdx = startMode == DeleteStartMode.SpecificPosition
                ? startPos1Based - 1
                : (string.IsNullOrEmpty(startChar) ? -1 : src.IndexOf(startChar[0]));
            if (startIdx < 0 || startIdx >= src.Length) continue;

            int endIdx = endMode switch
            {
                DeleteEndMode.UntilEnd => src.Length - 1,
                DeleteEndMode.SpecificPosition => Math.Min(endPos1Based - 1, src.Length - 1),
                DeleteEndMode.PositionOfChar => string.IsNullOrEmpty(endChar) ? -1 : src.IndexOf(endChar[0], startIdx),
                _ => -1
            };
            if (endIdx < startIdx) continue;

            item.NewName = src.Remove(startIdx, endIdx - startIdx + 1);
        }
    }

    public static void DeleteSpecial(IList<FileItem> items, DeleteSpecialMode mode)
    {
        if (mode == DeleteSpecialMode.None) return;
        foreach (var item in items)
        {
            if (!item.IsSelected) continue;
            string src = item.NewName;
            item.NewName = mode switch
            {
                DeleteSpecialMode.AllSpaces => src.Replace(" ", string.Empty),
                DeleteSpecialMode.DuplicateSpaces => Regex.Replace(src, @" {2,}", " "),
                DeleteSpecialMode.Accents => RemoveAccents(src),
                DeleteSpecialMode.Digits => Regex.Replace(src, @"\d+", string.Empty),
                DeleteSpecialMode.TrimEdges => src.Trim(),
                _ => src
            };
        }
    }

    public static string RemoveAccents(string input)
    {
        string normalized = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    // ==================== PADRÃO INDEXADO ====================

    public static void ApplyIndexedPattern(
        IList<FileItem> items,
        int minDigits, int startAt, int increment,
        string prefix, string suffix)
    {
        int current = startAt;
        string fmt = "D" + Math.Clamp(minDigits, 1, 10);
        foreach (var item in items)
        {
            if (!item.IsSelected) continue;
            string numStr = current.ToString(fmt, CultureInfo.InvariantCulture);
            string pre = prefix.Replace("<atual>", item.NewName, StringComparison.OrdinalIgnoreCase);
            string suf = suffix.Replace("<atual>", item.NewName, StringComparison.OrdinalIgnoreCase);
            item.NewName = pre + numStr + suf;
            current += increment;
        }
    }

    // ==================== MP3 (ID3 v1 & v2) ====================

    private static readonly string[] Mp3TagNames = { "Titulo", "Artista", "Album", "Genero", "Ano", "Comentario", "Numero" };

    public static void ApplyMp3Pattern(
        IList<FileItem> items, string pattern,
        bool requireAllTags, bool replaceMissingWithText, string missingReplacement,
        TagApplyMode applyMode)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return;
        var usedTags = Mp3TagNames.Where(t => pattern.Contains($"<{t}>", StringComparison.OrdinalIgnoreCase)).ToList();

        foreach (var item in items)
        {
            if (!item.IsSelected) continue;
            if (!item.OriginalExtension.Equals("mp3", StringComparison.OrdinalIgnoreCase) &&
                !item.NewExtension.Equals("mp3", StringComparison.OrdinalIgnoreCase))
                continue;

            var tags = item.GetId3Tags();
            int present = usedTags.Count(t => !string.IsNullOrWhiteSpace(tags.GetTag(t)));
            if (usedTags.Count > 0)
            {
                if (requireAllTags && present < usedTags.Count) continue;
                if (!requireAllTags && present == 0) continue;
            }

            string built = pattern;
            foreach (string tagName in Mp3TagNames)
            {
                string val = tags.GetTag(tagName).Trim();
                if (string.IsNullOrEmpty(val))
                    val = replaceMissingWithText ? missingReplacement : string.Empty;
                built = built.Replace($"<{tagName}>", SanitizeFileNamePart(val), StringComparison.OrdinalIgnoreCase);
            }

            built = SanitizeFileNamePart(built).Trim();
            if (string.IsNullOrEmpty(built)) continue;

            item.NewName = applyMode switch
            {
                TagApplyMode.ReplaceFullName => built,
                TagApplyMode.InsertAtStart => built + item.NewName,
                TagApplyMode.InsertAtEnd => item.NewName + built,
                _ => built
            };
        }
    }

    // ==================== EXIF (FOTOS JPEG) ====================

    private static readonly string[] ExifTagNames =
    {
        "ExifData", "ExifDataISO", "ExifHora", "ExifAno", "ExifMes", "ExifDia", "ExifCamera", "ExifMarca", "ExifResolucao"
    };

    public static void ApplyExifPattern(
        IList<FileItem> items, string pattern,
        bool requireAllTags, bool replaceMissingWithText, string missingReplacement,
        TagApplyMode applyMode)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return;
        var usedTags = ExifTagNames.Where(t => pattern.Contains($"<{t}>", StringComparison.OrdinalIgnoreCase)).ToList();

        foreach (var item in items)
        {
            if (!item.IsSelected) continue;
            if (!item.OriginalExtension.Equals("jpg", StringComparison.OrdinalIgnoreCase) &&
                !item.OriginalExtension.Equals("jpeg", StringComparison.OrdinalIgnoreCase))
                continue;

            var exif = item.GetExifInfo();
            int present = usedTags.Count(t => !string.IsNullOrWhiteSpace(exif.GetTag(t)));
            if (usedTags.Count > 0)
            {
                if (requireAllTags && present < usedTags.Count) continue;
                if (!requireAllTags && present == 0) continue;
            }

            string built = pattern;
            foreach (string tagName in ExifTagNames)
            {
                string val = exif.GetTag(tagName).Trim();
                if (string.IsNullOrEmpty(val))
                    val = replaceMissingWithText ? missingReplacement : string.Empty;
                built = built.Replace($"<{tagName}>", SanitizeFileNamePart(val), StringComparison.OrdinalIgnoreCase);
            }

            built = built.Replace("<atual>", item.NewName, StringComparison.OrdinalIgnoreCase);
            built = SanitizeFileNamePart(built).Trim();
            if (string.IsNullOrEmpty(built)) continue;

            item.NewName = applyMode switch
            {
                TagApplyMode.ReplaceFullName => built,
                TagApplyMode.InsertAtStart => built + item.NewName,
                TagApplyMode.InsertAtEnd => item.NewName + built,
                _ => built
            };
        }
    }

    public static string SanitizeFileNamePart(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var sb = new StringBuilder(value.Length);
        foreach (char c in value)
            if (Array.IndexOf(InvalidFileNameChars, c) < 0) sb.Append(c);
        return sb.ToString();
    }

    // ==================== REGEX ====================

    public static void ApplyRegex(
        IList<FileItem> items, string pattern, string replacement,
        bool firstOnly, bool shortestMatch, bool keepUnmatched, bool caseSensitive)
    {
        if (string.IsNullOrEmpty(pattern)) return;
        var regex = BoostRegexEngine.Compile(pattern, caseSensitive, shortestMatch);
        foreach (var item in items)
        {
            if (!item.IsSelected) continue;
            item.NewName = BoostRegexEngine.Replace(item.NewName, regex, replacement, firstOnly, keepUnmatched);
        }
    }

    // ==================== DETECÇÃO DE CONFLITOS (LISTA + DISCO) ====================

    public static int RefreshConflicts(IList<FileItem> items)
    {
        var activeSourceSet = new HashSet<string>(
            items.Where(i => i.WillChange).Select(i => i.FullPath),
            StringComparer.OrdinalIgnoreCase);

        var targetCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            string effectiveTarget = item.IsSelected ? item.NewFullPath : item.FullPath;
            targetCounts[effectiveTarget] = targetCounts.TryGetValue(effectiveTarget, out int c) ? c + 1 : 1;
        }

        int conflictCount = 0;
        foreach (var item in items)
        {
            if (!item.WillChange)
            {
                item.Conflict = FileConflictKind.None;
                continue;
            }

            if (item.HasInvalidName)
            {
                item.Conflict = FileConflictKind.InvalidName;
                conflictCount++;
                continue;
            }

            string target = item.NewFullPath;
            if (targetCounts.TryGetValue(target, out int cnt) && cnt > 1)
            {
                item.Conflict = FileConflictKind.DuplicateInBatch;
                conflictCount++;
                continue;
            }

            bool isCaseOnlySameFile = string.Equals(item.FullPath, target, StringComparison.OrdinalIgnoreCase);
            bool collidingWithBatchSource = activeSourceSet.Contains(target);

            if (!isCaseOnlySameFile && !collidingWithBatchSource && File.Exists(target))
            {
                item.Conflict = FileConflictKind.AlreadyExistsOnDisk;
                conflictCount++;
                continue;
            }

            item.Conflict = FileConflictKind.None;
        }

        return conflictCount;
    }

    // ==================== EXECUÇÃO SEGURA EM DUAS FASES + DESFAZER ====================

    public static BatchRenameResult ExecuteBatchRename(IList<FileItem> items, IProgress<(int Done, int Total)>? progress = null)
    {
        var result = new BatchRenameResult();
        var toRename = items.Where(i => i.WillChange).ToList();
        result.TotalChanged = toRename.Count;
        if (toRename.Count == 0) return result;

        var sourceSet = new HashSet<string>(toRename.Select(i => i.FullPath), StringComparer.OrdinalIgnoreCase);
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
                result.Errors.Add($"{item.OriginalFileName} -> Conflito duplicado: \"{item.NewFileName}\"");
                continue;
            }

            bool isCaseOnly = string.Equals(item.FullPath, finalPath, StringComparison.OrdinalIgnoreCase);
            bool collidesWithSource = !isCaseOnly && sourceSet.Contains(finalPath);

            if (!isCaseOnly && !collidesWithSource && File.Exists(finalPath))
            {
                result.Errors.Add($"{item.OriginalFileName} -> Já existe no disco: \"{item.NewFileName}\"");
                continue;
            }

            if (isCaseOnly || collidesWithSource)
            {
                string tempPath = Path.Combine(item.Directory, $".__re_tmp_{Guid.NewGuid():N}");
                try
                {
                    File.Move(item.FullPath, tempPath);
                    staged.Add((item, tempPath, finalPath, true));
                }
                catch (Exception ex) { result.Errors.Add($"{item.OriginalFileName} -> {ex.Message}"); }
            }
            else
            {
                staged.Add((item, item.FullPath, finalPath, false));
            }
        }

        int done = 0;
        int total = staged.Count;
        foreach (var entry in staged)
        {
            string oldFullPath = entry.Item.FullPath;
            try
            {
                if (File.Exists(entry.FinalPath))
                {
                    if (entry.UsedTemp && File.Exists(entry.CurrentPath))
                        File.Move(entry.CurrentPath, oldFullPath);
                    result.Errors.Add($"{entry.Item.OriginalFileName} -> Destino já existe: \"{entry.Item.NewFileName}\"");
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

    public static BatchRenameResult UndoDiskRename(IReadOnlyList<DiskRenamePair> pairs, IList<FileItem> currentItems)
    {
        var result = new BatchRenameResult { TotalChanged = pairs.Count };
        if (pairs.Count == 0) return result;

        var byCurrentPath = currentItems.ToDictionary(i => i.FullPath, StringComparer.OrdinalIgnoreCase);
        var staged = new List<(DiskRenamePair Pair, string TempPath)>();

        foreach (var p in pairs)
        {
            if (!File.Exists(p.NewFullPath))
            {
                result.Errors.Add($"{Path.GetFileName(p.NewFullPath)} -> Arquivo não encontrado para desfazer.");
                continue;
            }
            string dir = Path.GetDirectoryName(p.NewFullPath) ?? string.Empty;
            string tmp = Path.Combine(dir, $".__re_undo_{Guid.NewGuid():N}");
            try
            {
                File.Move(p.NewFullPath, tmp);
                staged.Add((p, tmp));
            }
            catch (Exception ex) { result.Errors.Add($"{Path.GetFileName(p.NewFullPath)} -> {ex.Message}"); }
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
}
