using UnityEngine;

// Persistent profile counters shown by the title flow. The Web game stores
// per-faction wins/best/fails; the canonical port keeps the same keys for the
// values it can currently record (wins and failed runs).
public static class TitleProgress
{
    public static int Wins(string factionId)
    {
        return PlayerPrefs.GetInt("gg_progress_wins_" + factionId, 0);
    }

    public static int Fails(string factionId)
    {
        return PlayerPrefs.GetInt("gg_progress_fails_" + factionId, 0);
    }

    public static int Best(string factionId)
    {
        return PlayerPrefs.GetInt("gg_progress_best_" + factionId, 0);
    }

    public static void RecordBest(string factionId, int score)
    {
        if (score <= Best(factionId)) return;
        PlayerPrefs.SetInt("gg_progress_best_" + factionId, score);
        PlayerPrefs.Save();
    }

    public static void RecordWin(string factionId)
    {
        PlayerPrefs.SetInt("gg_progress_wins_" + factionId, Wins(factionId) + 1);
        PlayerPrefs.Save();
    }

    public static void RecordFail(string factionId)
    {
        PlayerPrefs.SetInt("gg_progress_fails_" + factionId, Fails(factionId) + 1);
        PlayerPrefs.Save();
    }

    public static bool ChaosUnlocked
    {
        get { return Wins("plant") >= 1 && Wins("human") >= 1 && Wins("third") >= 1; }
    }
}
