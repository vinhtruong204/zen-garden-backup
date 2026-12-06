using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ZenGardenBackup.Backup;

/// <summary>
/// Reads a MIUI "AllBackup" zip. Each zip holds descript.xml plus one .bak per app.
/// A .bak is a small MIUI text header wrapping a standard ANDROID BACKUP stream:
///
///     MIUI BACKUP\n 2\n &lt;pkg&gt; &lt;app label&gt;\n &lt;feature&gt;\n &lt;flag&gt;\n
///     ANDROID BACKUP\n &lt;version&gt;\n &lt;compressed 0|1&gt;\n &lt;encryption&gt;\n
///     &lt;ustar tar stream&gt;
///
/// The header length varies with the package and app-label length, so the tar offset
/// is found by parsing rather than by a fixed constant.
/// </summary>
public static class BackupArchive
{
    /// <summary>Opens a zip and reports which packages it contains. Throws if it is not a valid MIUI backup.</summary>
    public static BackupInfo Inspect(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);

        var descript = zip.GetEntry("descript.xml")
            ?? throw new InvalidDataException("Not a MIUI backup: descript.xml is missing.");

        var packages = new List<string>();
        string? bakName = null;
        long bakSize = 0;

        using (var s = descript.Open())
        {
            var doc = XDocument.Load(s);
            foreach (var pkg in doc.Descendants("package"))
            {
                var name = pkg.Element("packageName")?.Value;
                if (!string.IsNullOrWhiteSpace(name)) packages.Add(name!);
            }
        }

        foreach (var e in zip.Entries)
        {
            if (e.FullName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            {
                bakName = e.FullName;
                bakSize = e.Length;
                break;
            }
        }

        if (bakName is null)
            throw new InvalidDataException("Not a MIUI backup: no .bak payload inside the zip.");

        return new BackupInfo(zipPath, packages, bakName, bakSize);
    }

    /// <summary>
    /// Extracts the save-relevant trees (files/, shared_prefs/, databases/) out of the
    /// .bak inside the zip. The APK and the dex/oat caches are deliberately skipped -
    /// they are the bulk of the archive and are worthless for reading progress.
    /// Returns the number of files written, or -1 if the payload is compressed/encrypted.
    /// </summary>
    public static int ExtractSaveData(string zipPath, string outDir, Action<string> log, CancellationToken ct)
    {
        using var zip = ZipFile.OpenRead(zipPath);

        var bak = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("No .bak payload inside the zip.");

        using var raw = bak.Open();
        using var stream = new BufferedStream(raw, 1 << 20);

        // --- Parse the MIUI + ANDROID BACKUP text headers, byte-exactly. ---
        string? line;
        int guard = 0;
        bool found = false;

        while ((line = ReadLine(stream)) != null && guard++ < 32)
        {
            if (line == "ANDROID BACKUP") { found = true; break; }
        }

        if (!found)
            throw new InvalidDataException("ANDROID BACKUP header not found inside the .bak.");

        var version = ReadLine(stream);
        var compressed = ReadLine(stream);
        var encryption = ReadLine(stream);

        log($"  payload: ANDROID BACKUP v{version}, compressed={compressed}, encryption={encryption}");

        if (compressed != "0")
        {
            log("  payload is deflate-compressed - skipping extraction (the zip is still restorable).");
            return -1;
        }
        if (!string.Equals(encryption, "none", StringComparison.OrdinalIgnoreCase))
        {
            log($"  payload is encrypted ({encryption}) - skipping extraction (the zip is still restorable).");
            return -1;
        }

        // Stream position is now exactly at the start of the ustar data.
        var root = Path.GetFullPath(outDir);
        Directory.CreateDirectory(root);

        int written = 0;
        using var tar = new TarReader(stream, leaveOpen: true);

        while (tar.GetNextEntry() is { } entry)
        {
            ct.ThrowIfCancellationRequested();

            var mapped = MapEntry(entry.Name);
            if (mapped is null) continue;

            var dest = Path.GetFullPath(Path.Combine(root, mapped));

            // Reject tar-slip: anything resolving outside the output root.
            if (!dest.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                log($"  ! skipped suspicious path: {entry.Name}");
                continue;
            }

            if (entry.EntryType is TarEntryType.Directory)
            {
                Directory.CreateDirectory(dest);
                continue;
            }

            if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
                continue;

            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

            using (var outFile = File.Create(dest))
                entry.DataStream?.CopyTo(outFile);

            written++;
        }

        return written;
    }

    /// <summary>
    /// Runs <see cref="PvzSaveRepair"/> on every saved game (files/userdata/game*_*.dat) in the
    /// backup. If any file changed, writes a copy of the backup to <paramref name="outZip"/> and
    /// stamps its descript.xml with <paramref name="stamp"/>, so that the phone lists it as a
    /// new backup. The input zip is never modified. Returns the number of files repaired.
    /// </summary>
    public static int RepairPvzSaves(string inZip, string outZip, DateTime stamp, Action<string> log, CancellationToken ct)
    {
        using var zin = ZipFile.OpenRead(inZip);
        var bakEntry = zin.Entries.FirstOrDefault(e => e.FullName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("No .bak payload inside the zip.");
        if (bakEntry.Length > int.MaxValue - 64)
            throw new InvalidDataException("The backup payload is too large to repair (over 2 GB).");

        var bak = new byte[bakEntry.Length];
        using (var s = bakEntry.Open()) s.ReadExactly(bak);
        ct.ThrowIfCancellationRequested();

        int tarStart = FindTarStart(bak);
        int repaired = 0, saves = 0;

        foreach (var (name, offset, length) in TarFiles(bak, tarStart))
        {
            ct.ThrowIfCancellationRequested();
            if (!Regex.IsMatch(name, @"^apps/[^/]+/f/userdata/game\d+_\d+\.dat$")) continue;
            saves++;

            var file = bak.AsSpan(offset, length).ToArray();
            var result = PvzSaveRepair.Repair(file);
            log($"  {Path.GetFileName(name)}: {result.Message}");

            if (result.Outcome == PvzSaveRepair.Outcome.Repaired)
            {
                file.CopyTo(bak, offset); // same length, so no tar header changes
                repaired++;
            }
        }

        if (saves == 0) log("  no saved games found in this backup.");
        if (repaired == 0) return 0;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outZip))!);
        using var zout = ZipFile.Open(outZip, ZipArchiveMode.Create);
        foreach (var e in zin.Entries)
        {
            ct.ThrowIfCancellationRequested();
            byte[] data;
            if (e == bakEntry)
            {
                data = bak;
            }
            else
            {
                using var ms = new MemoryStream();
                using (var s = e.Open()) s.CopyTo(ms);
                data = ms.ToArray();
                if (e.FullName == "descript.xml")
                {
                    var ms2 = new DateTimeOffset(stamp).ToUnixTimeMilliseconds();
                    var xml = Regex.Replace(Encoding.UTF8.GetString(data), @"<date>\d+</date>", $"<date>{ms2}</date>");
                    data = Encoding.UTF8.GetBytes(xml);
                }
            }

            var ne = zout.CreateEntry(e.FullName, CompressionLevel.Optimal);
            ne.LastWriteTime = e.LastWriteTime;
            using var w = ne.Open();
            w.Write(data);
        }

        return repaired;
    }

    /// <summary>Finds the start of the tar stream: just after the 4 ANDROID BACKUP header lines.</summary>
    static int FindTarStart(byte[] bak)
    {
        var marker = "ANDROID BACKUP\n"u8;
        int start = bak.AsSpan(0, Math.Min(bak.Length, 8192)).IndexOf(marker);
        if (start < 0) throw new InvalidDataException("ANDROID BACKUP header not found inside the .bak.");

        int pos = start, lines = 0;
        var header = new List<string>();
        var sb = new StringBuilder();
        while (lines < 4 && pos < bak.Length)
        {
            byte b = bak[pos++];
            if (b == '\n') { header.Add(sb.ToString()); sb.Clear(); lines++; }
            else sb.Append((char)b);
        }

        if (header.Count < 4 || header[2] != "0" || !string.Equals(header[3], "none", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("This backup's payload is compressed or encrypted, so it can't be repaired.");
        return pos;
    }

    /// <summary>
    /// Lists the regular files in a ustar stream with the offset and length of their data.
    /// Handles pax ('x') and GNU long-name ('L') entries, which set the next file's name.
    /// </summary>
    static IEnumerable<(string Name, int Offset, int Length)> TarFiles(byte[] b, int pos)
    {
        string? pendingName = null;
        while (pos + 512 <= b.Length)
        {
            if (b.AsSpan(pos, 512).IndexOfAnyExcept((byte)0) < 0) yield break; // end-of-archive block

            string name = Ascii(b, pos, 100);
            string prefix = Ascii(b, pos + 345, 155);
            long size = ParseOctal(b, pos + 124, 12);
            char type = (char)b[pos + 156];
            int data = pos + 512;
            if (size < 0 || data + size > b.Length) throw new InvalidDataException("Damaged tar stream in the backup.");

            if (type == 'x')
            {
                foreach (var rec in Encoding.UTF8.GetString(b, data, (int)size).Split('\n'))
                {
                    int sp = rec.IndexOf(' '), eq = rec.IndexOf('=');
                    if (sp > 0 && eq > sp && rec[(sp + 1)..eq] == "path") pendingName = rec[(eq + 1)..];
                }
            }
            else if (type == 'L')
            {
                pendingName = Encoding.UTF8.GetString(b, data, (int)size).TrimEnd('\0');
            }
            else
            {
                var full = pendingName ?? (prefix.Length > 0 ? prefix + "/" + name : name);
                pendingName = null;
                if (type is '0' or '\0') yield return (full, data, (int)size);
            }

            pos = data + (int)((size + 511) / 512 * 512);
        }
    }

    static string Ascii(byte[] b, int at, int len)
    {
        var span = b.AsSpan(at, len);
        int nul = span.IndexOf((byte)0);
        return Encoding.UTF8.GetString(nul < 0 ? span : span[..nul]);
    }

    static long ParseOctal(byte[] b, int at, int len)
    {
        long v = 0;
        foreach (var c in b.AsSpan(at, len))
        {
            if (c is (byte)' ' or 0) { if (v > 0) break; continue; }
            if (c < '0' || c > '7') return -1;
            v = v * 8 + (c - '0');
        }
        return v;
    }

    /// <summary>
    /// Maps an android-backup tar path to a friendly output path, or null to skip.
    /// Layout is apps/&lt;pkg&gt;/&lt;bucket&gt;/... where a=apk, f=files, sp=shared_prefs,
    /// db=databases, r=app root, ef=external files.
    /// </summary>
    static string? MapEntry(string name)
    {
        var parts = name.Replace('\\', '/').Split('/', StringSplitOptions.None);
        if (parts.Length < 4) return null;
        if (parts[0] != "apps") return null;

        var bucket = parts[2];

        // Android filenames legally contain characters Windows forbids - Firebase
        // config files, for example, are named frc_1:1234:android:abcd_....json.
        // Sanitise every segment or File.Create throws on the colon.
        var segments = parts.Skip(3).Select(SanitizeSegment).Where(s => s.Length > 0).ToArray();
        if (segments.Length == 0) return null;

        var rest = string.Join(Path.DirectorySeparatorChar, segments);

        return bucket switch
        {
            "f" => Path.Combine("files", rest),
            "sp" => Path.Combine("shared_prefs", rest),
            "db" => Path.Combine("databases", rest),
            _ => null, // a/ (apk) and r/ (dex + webview caches) are intentionally dropped
        };
    }

    static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

    /// <summary>Makes one path segment safe for NTFS without collapsing distinct names.</summary>
    static string SanitizeSegment(string segment)
    {
        if (segment is "." or "..") return "";

        var sb = new StringBuilder(segment.Length);
        foreach (var c in segment)
            sb.Append(Array.IndexOf(InvalidChars, c) >= 0 ? '_' : c);

        // Windows silently strips trailing dots and spaces; strip them ourselves so
        // the name on disk matches what we think we wrote.
        var s = sb.ToString().TrimEnd('.', ' ');
        return s.Length == 0 ? "_" : s;
    }

    /// <summary>Reads one LF-terminated ASCII line, consuming exactly its bytes and no more.</summary>
    static string? ReadLine(Stream s)
    {
        var sb = new StringBuilder(64);
        int b;
        while ((b = s.ReadByte()) != -1)
        {
            if (b == '\n') return sb.ToString().TrimEnd('\r');
            sb.Append((char)b);
            if (sb.Length > 4096) return null; // not a text header; bail out
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }
}
