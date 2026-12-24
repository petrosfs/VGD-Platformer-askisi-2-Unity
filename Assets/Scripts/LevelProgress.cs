using UnityEngine;

/// <summary>
/// Πόσα νομίσματα έχει κάθε πίστα και ποιες πίστες είναι ανοιχτές. Οι δύο πρώτες είναι πάντα. Οι επόμενες ανοίγουν
/// όταν ο παίκτης έχει μαζέψει αρκετά νομίσματα σε καθεμία από τις προηγούμενες χωριστά.
/// Στα PlayerPrefs αποθηκεύονται τα περισσότερα νομίσματα που μάζεψε σε μια προσπάθεια που έφτασε στη σημαία.
/// </summary>
public static class LevelProgress
{
    static readonly string[] LEVELS = { "Level1", "Level2", "Level3", "Level4" };

    /// <summary>Σταθερό πλήθος νομισμάτων κάθε πίστας, ίδιο σε όλες τις δυσκολίες.</summary>
    public static readonly int[] COIN_TOTALS = { 60, 70, 75, 80 };

    const int LEVEL3_PERCENT = 75;
    const int LEVEL4_PERCENT = 80;
    const string BEST_KEY = "BestCoins_";

    public static string FirstLevel => LEVELS[0];

    public static int CoinTotal(string level)
    {
        return COIN_TOTALS[System.Array.IndexOf(LEVELS, level)];
    }

    /// <summary>Καλείται στον τερματισμό. Μια χειρότερη προσπάθεια δεν αλλάζει την αποθηκευμένη.</summary>
    public static void Save(string level, int coins)
    {
        if (coins <= PlayerPrefs.GetInt(BEST_KEY + level, 0)) return;
        PlayerPrefs.SetInt(BEST_KEY + level, coins);
        PlayerPrefs.Save();
    }

    public static bool IsUnlocked(string level)
    {
        int index = System.Array.IndexOf(LEVELS, level);
        if (index < 2) return true;

        int percent = index == 2 ? LEVEL3_PERCENT : LEVEL4_PERCENT;
        for (int i = 0; i < index; i++)
        {
            // Σύγκριση με ακέραιους, άρα χωρίς στρογγύλεμα.
            int best = PlayerPrefs.GetInt(BEST_KEY + LEVELS[i], 0);
            if (best * 100 < percent * COIN_TOTALS[i]) return false;
        }
        return true;
    }
}
