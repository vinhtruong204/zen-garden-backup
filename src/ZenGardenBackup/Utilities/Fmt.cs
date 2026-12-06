namespace ZenGardenBackup.Utilities;

/// <summary>Human-readable formatting helpers.</summary>
public static class Fmt
{
    public static string Bytes(long n)
    {
        string[] u = ["B", "KB", "MB", "GB", "TB"];
        double d = n;
        int i = 0;
        while (d >= 1024 && i < u.Length - 1) { d /= 1024; i++; }
        return i == 0 ? $"{n} {u[i]}" : $"{d:0.##} {u[i]}";
    }
}
