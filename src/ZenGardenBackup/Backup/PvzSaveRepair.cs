namespace ZenGardenBackup.Backup;

/// <summary>
/// Fixes the Plants vs. Zombies FREE (Android, 64-bit) crash where tapping Continue on a
/// saved game and then collecting a coin force-closes the game.
///
/// Cause: a Coin keeps a raw <c>const char*</c> at +0xE8. The game writes it into the save
/// as-is, and Coin::Loaded() does not reset it. After a relaunch, ASLR has moved the
/// library, so Coin::ScoreCoin reads a dangling pointer and crashes (SIGSEGV in strlen).
///
/// Fix: mark every coin saved on the lawn as dead (byte +0x4C). The game skips dead coins,
/// so they are never collected. You only lose the few coins that were lying on the lawn.
///
/// Save layout (game&lt;user&gt;_&lt;mode&gt;.dat): [int 12][uint 0xFEEDDEAD][uint version][uint ?]
/// then the board, including one TodLib DataArray per object type, back to back:
///     [uint freeListHead][uint maxUsedCount][uint size]
///     maxUsedCount x ( [uint id]  and, if id &gt;&gt; 16 != 0 (alive):  [int len][len bytes] )
/// The arrays are found by structure: Plant (0x168-byte records), Projectile (0xB0),
/// Coin (0xF8), then LawnMower (0x68), each starting where the previous one ends.
/// </summary>
public static class PvzSaveRepair
{
    const uint Magic = 0xFEEDDEAD;
    const int PlantSize = 0x168, ProjectileSize = 0xB0, CoinSize = 0xF8, MowerSize = 0x68;
    const int CoinDeadOffset = 0x4C, CoinLabelOffset = 0xE8;
    const int MaxSlots = 4096;

    public enum Outcome { Repaired, NothingToFix, NotRecognized }

    public sealed record Result(Outcome Outcome, int CoinsFixed, string Message);

    /// <summary>Repairs <paramref name="save"/> in place.</summary>
    public static Result Repair(byte[] save)
    {
        if (save.Length < 32 || U32(save, 0) != 12 || U32(save, 4) != Magic)
            return new(Outcome.NotRecognized, 0, "not a PvZ saved game (bad header)");

        var candidates = new HashSet<int>();
        bool sawBoard = false;

        for (int h = 16; h + 12 <= save.Length; h++)
        {
            var plants = ParseArray(save, h, PlantSize);
            if (plants is null) continue;
            var projectiles = ParseArray(save, plants.End, ProjectileSize);
            if (projectiles is null) continue;
            var coins = ParseArray(save, projectiles.End, CoinSize);
            if (coins is null) continue;
            if (ParseArray(save, coins.End, MowerSize) is null) continue;

            // Runs of zero bytes parse as chains of empty arrays, so they could line up a
            // different array (e.g. grid items, also 0xF8) as "coins". Anchor on a Plant array
            // that really holds plants: every board in play has some.
            if (plants.Alive.Count == 0) continue;

            sawBoard = true;
            if (coins.Alive.Count > 0) candidates.Add(coins.Start);
        }

        if (candidates.Count == 0)
            return sawBoard
                ? new(Outcome.NothingToFix, 0, "no coins saved on the lawn")
                : new(Outcome.NotRecognized, 0, "left untouched (no board with plants found)");

        if (candidates.Count > 1)
            return new(Outcome.NotRecognized, 0, $"ambiguous layout ({candidates.Count} possible coin lists), left untouched");

        var coinArray = ParseArray(save, candidates.First(), CoinSize)!;
        int fixedCount = 0;
        foreach (var obj in coinArray.Alive)
        {
            byte dead = save[obj + CoinDeadOffset];
            // CoinInitialize always points the label at a string, so a real coin has it set.
            if (dead > 1 || BitConverter.ToUInt64(save, obj + CoinLabelOffset) == 0)
                return new(Outcome.NotRecognized, 0, "coin record has an unexpected layout, left untouched");
            if (dead == 0) fixedCount++;
        }

        if (fixedCount == 0)
            return new(Outcome.NothingToFix, 0, "saved coins are already marked collected");

        foreach (var obj in coinArray.Alive)
            save[obj + CoinDeadOffset] = 1;

        return new(Outcome.Repaired, fixedCount,
            $"marked {fixedCount} coin{(fixedCount == 1 ? "" : "s")} left on the lawn as collected");
    }

    sealed record ArrayInfo(int Start, int End, List<int> Alive);

    /// <summary>
    /// Parses one DataArray at <paramref name="at"/>, requiring every alive record to be
    /// <paramref name="recordSize"/> bytes. Returns null if the bytes are not such an array.
    /// </summary>
    static ArrayInfo? ParseArray(byte[] d, int at, int recordSize)
    {
        if (at < 0 || at + 12 > d.Length) return null;
        uint free = U32(d, at), max = U32(d, at + 4), size = U32(d, at + 8);
        if (max > MaxSlots || size > max || free > max) return null;

        int p = at + 12;
        var alive = new List<int>();
        for (uint slot = 0; slot < max; slot++)
        {
            if (p + 4 > d.Length) return null;
            uint id = U32(d, p);
            p += 4;

            if (id >> 16 == 0)
            {
                // Free slot: holds the index of the next free slot.
                if (id > max) return null;
                continue;
            }

            if ((id & 0xFFFF) != slot) return null;
            if (p + 4 > d.Length || U32(d, p) != recordSize) return null;
            p += 4;
            if (p + recordSize > d.Length) return null;
            alive.Add(p);
            p += recordSize;
        }

        return alive.Count == size ? new ArrayInfo(at, p, alive) : null;
    }

    static uint U32(byte[] d, int o) => BitConverter.ToUInt32(d, o);
}
