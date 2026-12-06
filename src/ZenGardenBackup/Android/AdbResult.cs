namespace ZenGardenBackup.Android;

/// <summary>Exit code and captured output of one adb invocation.</summary>
public sealed record AdbResult(int ExitCode, string StdOut, string StdErr)
{
    public bool Ok => ExitCode == 0;
    public string All => (StdOut + "\n" + StdErr).Trim();
}
