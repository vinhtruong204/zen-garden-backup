namespace ZenGardenBackup.Android;

/// <summary>One line of `adb devices -l`.</summary>
public sealed record DeviceInfo(string Serial, string State, string Model)
{
    public bool IsReady => State == "device";
}
