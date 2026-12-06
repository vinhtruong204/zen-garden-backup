namespace ZenGardenBackup.Backup;

/// <summary>What a MIUI backup zip contains: the packages listed in descript.xml and its .bak payload.</summary>
public sealed record BackupInfo(string ZipPath, List<string> Packages, string? BakEntryName, long BakSize);
