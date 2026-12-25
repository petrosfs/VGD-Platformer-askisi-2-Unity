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

    /// <summary>Πόσα νομίσματα χρειάζονται στις πίστες 1, 2 και 3. Η 3η πίστα ζητά τα δύο πρώτα, η 4η και τα τρία.</summary>
    static readonly int[] COINS_NEEDED = { 53, 60, 65 };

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

        for (int i = 0; i < index; i++)
            if (PlayerPrefs.GetInt(BEST_KEY + LEVELS[i], 0) < COINS_NEEDED[i]) return false;
        return true;
    }
}
