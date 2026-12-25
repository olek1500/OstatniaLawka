using System;
using Godot;

namespace OstatniaLawka;

public enum ItemId { Tube, Pellets, Pouches, Coil, Filter, LedCap }

/// Prices: cena kolejnych poziomów (ulepszenia) albo jedna cena (zużywalne i spluwka).
public sealed record ShopItem(ItemId Id, string Name, string Blurb, int[] Prices, int Pack, int Max)
{
    public bool Consumable => Id is ItemId.Pellets or ItemId.Pouches;
}

/// Portfel i plecak gracza. Trwałe, zapisywane przez SaveData.
public static class Inventory
{
    public static readonly ShopItem[] Shop =
    {
        new(ItemId.Tube, "Spluwka", "Obudowa długopisu i dobre płuca. W zestawie 3 kulki. Trafiony kapuś zasypia, a kulka w ścianę odwraca uwagę.", new[] { 70 }, 3, 1),
        new(ItemId.Pellets, "Kulki z papieru", "Pięć sztuk, ręcznie żute.", new[] { 20 }, 5, 15),
        new(ItemId.Pouches, "Saszetki nikotynowe", "Dwie sztuki. Przez 20 s każdy buch liczy się o 60% bardziej. Od trzeciej na lekcji łapie czkawka.", new[] { 25 }, 2, 6),
        new(ItemId.Coil, "Lepsza grzałka", "Płuca napełniają się szybciej.", new[] { 90, 160 }, 1, 2),
        new(ItemId.Filter, "Filtr z pracowni chemicznej", "Mniejsza chmura przy tym samym buchu.", new[] { 100, 180 }, 1, 2),
        new(ItemId.LedCap, "Zatyczka na diodę", "Urządzenie mniej rzuca się w oczy, zwłaszcza po ciemku.", new[] { 80 }, 1, 1),
    };

    public const float BoostTime = 20f, BoostGain = 1.6f, StunTime = 15f;
    public const int SafePouches = 2;

    public static int Money;
    static readonly int[] Count = new int[6];

    public static int Has(ItemId id) => Count[(int)id];
    public static void Set(ItemId id, int n) => Count[(int)id] = n;
    public static ShopItem Info(ItemId id) => Shop[(int)id];

    public static float InhaleTime => Has(ItemId.Coil) switch { 0 => 2f, 1 => 1.6f, _ => 1.3f };
    public static float CloudMul => Has(ItemId.Filter) switch { 0 => 1f, 1 => 0.82f, _ => 0.68f };
    public static float VapeVisible => Has(ItemId.LedCap) > 0 ? 0.6f : 1f;

    /// Cena następnej sztuki lub poziomu; -1 = nie da się już kupić.
    public static int Price(ItemId id)
    {
        var it = Info(id);
        if (id == ItemId.Pellets && Has(ItemId.Tube) == 0) return -1;
        if (it.Consumable) return Has(id) >= it.Max ? -1 : it.Prices[0];
        return Has(id) >= it.Max ? -1 : it.Prices[Has(id)];
    }

    /// Dlaczego nie można kupić (po polsku), albo "" gdy można.
    public static string Blocker(ItemId id)
    {
        if (id == ItemId.Pellets && Has(ItemId.Tube) == 0) return "Najpierw spluwka";
        int p = Price(id);
        if (p < 0) return Info(id).Consumable ? "Plecak pełny" : "Masz już najlepsze";
        return Money < p ? "Za mało kasy" : "";
    }

    public static bool TryBuy(ItemId id)
    {
        if (Blocker(id) != "") return false;
        Money -= Price(id);
        var it = Info(id);
        if (it.Consumable) Count[(int)id] = Math.Min(it.Max, Has(id) + it.Pack);
        else
        {
            Count[(int)id]++;
            if (id == ItemId.Tube) Count[(int)ItemId.Pellets] = Math.Min(Info(ItemId.Pellets).Max, Has(ItemId.Pellets) + it.Pack);
        }
        SaveData.Save();
        Bus.RaiseMoney(Money);
        return true;
    }

    /// Zużywa jedną sztukę (kulka, saszetka). Zapis na dysk dopiero na koniec lekcji.
    public static bool Use(ItemId id)
    {
        if (Has(id) <= 0) return false;
        Count[(int)id]--;
        return true;
    }

    public static void Earn(int zl)
    {
        Money = Mathf.Min(9999, Money + zl);
        Bus.RaiseMoney(Money);
    }
}
