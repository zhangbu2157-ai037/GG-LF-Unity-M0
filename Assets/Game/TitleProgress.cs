using System;
using UnityEngine;

// Persistent per-profile counters shown by the title flow. The Web game
// stores per-save wins/best/fails; the canonical port namespaces the same
// counters by fixed save slot. Slot 1 keeps the original unprefixed keys so
// existing saves migrate without a copy step.
public static class TitleProgress
{
    public const string DefaultSlot = "slot1";
    public static readonly string[] Slots = { "slot1", "slot2", "slot3" };

    public static string CurrentSlot
    {
        get
        {
            string slot = PlayerPrefs.GetString("gg_profile_current_slot", DefaultSlot);
            return Array.IndexOf(Slots, slot) >= 0 ? slot : DefaultSlot;
        }
    }

    public static void SetCurrentSlot(string slot)
    {
        if (Array.IndexOf(Slots, slot) < 0) slot = DefaultSlot;
        PlayerPrefs.SetString("gg_profile_current_slot", slot);
        PlayerPrefs.Save();
    }

    public static string SlotNumber(string slot)
    {
        int index = Array.IndexOf(Slots, slot);
        return index >= 0 ? "0" + (index + 1) : "01";
    }

    public static string LawnNumberFor(string slot)
    {
        int index = Array.IndexOf(Slots, slot);
        return (index >= 0 ? index + 3 : 3).ToString("00");
    }

    public static string NameFor(string slot)
    {
        string name = PlayerPrefs.GetString("gg_profile_name_" + slot, "");
        return string.IsNullOrEmpty(name) ? "守备者 " + SlotNumber(slot) : name;
    }

    public static bool IsNameTakenByOtherSlot(string slot, string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) return false;
        foreach (var other in Slots)
        {
            if (other == slot) continue;
            if (string.Equals(NameFor(other), name, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public static bool SetNameFor(string slot, string name)
    {
        name = (name ?? "").Replace("\n", " ").Replace("\r", " ").Trim();
        if (name.Length > 16) name = name.Substring(0, 16);
        if (IsNameTakenByOtherSlot(slot, name)) return false;
        if (name.Length == 0) PlayerPrefs.DeleteKey("gg_profile_name_" + slot);
        else PlayerPrefs.SetString("gg_profile_name_" + slot, name);
        PlayerPrefs.Save();
        return true;
    }

    private static string Prefix(string slot)
    {
        return string.IsNullOrEmpty(slot) || slot == DefaultSlot
            ? "gg_progress_" : "gg_progress_" + slot + "_";
    }

    public static int Wins(string factionId) { return WinsFor(CurrentSlot, factionId); }
    public static int Fails(string factionId) { return FailsFor(CurrentSlot, factionId); }
    public static int Best(string factionId) { return BestFor(CurrentSlot, factionId); }
    public static int Waves(string factionId) { return WavesFor(CurrentSlot, factionId); }

    public static int WinsFor(string slot, string factionId)
    {
        return PlayerPrefs.GetInt(Prefix(slot) + "wins_" + factionId, 0);
    }

    public static int FailsFor(string slot, string factionId)
    {
        return PlayerPrefs.GetInt(Prefix(slot) + "fails_" + factionId, 0);
    }

    public static int BestFor(string slot, string factionId)
    {
        return PlayerPrefs.GetInt(Prefix(slot) + "best_" + factionId, 0);
    }

    public static int WavesFor(string slot, string factionId)
    {
        return PlayerPrefs.GetInt(Prefix(slot) + "waves_" + factionId, 0);
    }

    public static void RecordBest(string factionId, int score) { RecordBestFor(CurrentSlot, factionId, score); }
    public static void RecordWin(string factionId) { RecordWinFor(CurrentSlot, factionId); }
    public static void RecordFail(string factionId) { RecordFailFor(CurrentSlot, factionId); }
    public static void RecordWave(string factionId, int reachedWave) { RecordWaveFor(CurrentSlot, factionId, reachedWave); }

    public static void RecordBestFor(string slot, string factionId, int score)
    {
        if (score <= BestFor(slot, factionId)) return;
        PlayerPrefs.SetInt(Prefix(slot) + "best_" + factionId, score);
        PlayerPrefs.Save();
    }

    public static void RecordWinFor(string slot, string factionId)
    {
        PlayerPrefs.SetInt(Prefix(slot) + "wins_" + factionId, WinsFor(slot, factionId) + 1);
        PlayerPrefs.Save();
    }

    public static void RecordFailFor(string slot, string factionId)
    {
        PlayerPrefs.SetInt(Prefix(slot) + "fails_" + factionId, FailsFor(slot, factionId) + 1);
        PlayerPrefs.Save();
    }

    public static void RecordWaveFor(string slot, string factionId, int reachedWave)
    {
        if (reachedWave <= WavesFor(slot, factionId)) return;
        PlayerPrefs.SetInt(Prefix(slot) + "waves_" + factionId, reachedWave);
        PlayerPrefs.Save();
    }

    public static bool ChaosUnlocked { get { return ChaosUnlockedFor(CurrentSlot); } }

    public static bool ChaosUnlockedFor(string slot)
    {
        return WinsFor(slot, "plant") >= 1 && WinsFor(slot, "human") >= 1
            && WinsFor(slot, "third") >= 1;
    }
}
