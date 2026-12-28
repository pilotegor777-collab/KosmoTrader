namespace KosmoTrader;

public class Product
{
    public string Name { get; set; } = "";
    public int BasePrice { get; set; }
    public string Icon { get; set; } = "";
}

public class MarketItem
{
    public Product Product { get; set; } = new();
    public int Price { get; set; }
    public int Stock { get; set; }
    /// <summary>Спецпредмет (бочка, щит, сканер, улучшение хранилища), а не обычный товар.</summary>
    public bool IsSpecial { get; set; }
}

public enum SpecialKind
{
    None,
    FuelBarrel,     // Старая бочка с топлива
    EnergyShield,   // Энергетический щит
    Scanner,        // Сканер
    CargoUpgrade,   // Улучшение хранилища
    Pistol          // Пистолет (запугивание торговца)
}

/// <summary>
/// Модуль 2. Ассортимент товаров, генерация цен на каждой планете, покупка и продажа.
/// Цены детерминированы для пары (планета, seed).
/// </summary>
public class Market
{
    public List<Product> Products { get; } = new()
    {
        new Product { Name = "Руда",       BasePrice = 20,  Icon = "icon_ore" },
        new Product { Name = "Лёд",        BasePrice = 10,  Icon = "icon_ice" },
        new Product { Name = "Канистра топлива", BasePrice = 35, Icon = "icon_fuel" },
        new Product { Name = "Запчасти",   BasePrice = 60,  Icon = "icon_parts" },
        new Product { Name = "Кристаллы",  BasePrice = 120, Icon = "icon_crystal" },
        new Product { Name = "Медикаменты", BasePrice = 45, Icon = "icon_meds" },
    };

    /// <summary>Описание спецпредмета: имя, цена, иконка, шанс появления и вид эффекта.</summary>
    public class SpecialOffer
    {
        public string Name { get; init; } = "";
        public int Price { get; init; }
        public string Icon { get; init; } = "";
        public double Chance { get; init; }
        public SpecialKind Kind { get; init; }
        public string Description { get; init; } = "";
    }

    public const int CargoUpgradeAmount = 5;

    /// <summary>Шанс, что торговец на планете — агент космополиции под прикрытием (во время розыска): 5%.</summary>
    public const double UndercoverAgentChance = 0.05;

    /// <summary>Пять спецпредметов. Шанс появления проверяется на каждое посещение/обновление рынка.</summary>
    public List<SpecialOffer> Specials { get; } = new()
    {
        new SpecialOffer { Kind = SpecialKind.FuelBarrel,   Name = "Старая бочка с топливом", Price = 60,  Chance = 0.40, Icon = "icon_barrel",
            Description = "65% — +30 топлива, 35% — взрыв: -40 корпусу и -20 топлива." },
        new SpecialOffer { Kind = SpecialKind.EnergyShield, Name = "Энергетический щит",      Price = 100, Chance = 0.30, Icon = "icon_shield",
            Description = "+50 очков щита поверх корпуса. Ремонтом не восстанавливается." },
        new SpecialOffer { Kind = SpecialKind.Scanner,      Name = "Сканер",                   Price = 120, Chance = 0.25, Icon = "icon_scanner",
            Description = "Показывает цены планеты и раскрывает событие в полёте на неё." },
        new SpecialOffer { Kind = SpecialKind.CargoUpgrade, Name = "Улучшение хранилища",       Price = 160, Chance = 0.20, Icon = "icon_storage",
            Description = "+5 к вместимости трюма навсегда (максимум 50)." },
        new SpecialOffer { Kind = SpecialKind.Pistol,       Name = "Пистолет",                 Price = 350, Chance = 0.05, Icon = "icon_pistol",
            Description = "Запугивание: снизить цены покупки или поднять цены продажи. Провал — блокировка планеты или перестрелка." },
    };

    // ---------- Модификаторы цен (результат запугивания) ----------
    // Ключ товара: имя товара или AllProductsKey для «всех товаров планеты».
    public const string AllProductsKey = "*";
    private const double MinMultiplier = 0.1;
    private const double MaxMultiplier = 5.0;

    private readonly Dictionary<int, Dictionary<string, double>> _buyMods = new();
    private readonly Dictionary<int, Dictionary<string, double>> _sellMods = new();

    private static double Lookup(Dictionary<int, Dictionary<string, double>> mods, int planet, string product)
    {
        if (!mods.TryGetValue(planet, out var map)) return 1.0;
        if (map.TryGetValue(product, out double specific)) return specific;
        if (map.TryGetValue(AllProductsKey, out double all)) return all;
        return 1.0;
    }

    /// <summary>Множитель цены покупки товара на планете (1.0 — без изменений).</summary>
    public double GetBuyMultiplier(int planetIndex, string product) => Lookup(_buyMods, planetIndex, product);

    /// <summary>Множитель цены продажи товара на планете (1.0 — без изменений).</summary>
    public double GetSellMultiplier(int planetIndex, string product) => Lookup(_sellMods, planetIndex, product);

    /// <summary>
    /// Применить эффект запугивания: productName == null — ко всем товарам планеты.
    /// reduceBuy: снизить цену покупки на percent%, иначе поднять цену продажи на percent%.
    /// </summary>
    public void ApplyPriceChange(int planetIndex, string? productName, bool reduceBuy, int percent)
    {
        if (percent <= 0) return;
        string key = string.IsNullOrEmpty(productName) ? AllProductsKey : productName;
        var mods = reduceBuy ? _buyMods : _sellMods;
        if (!mods.TryGetValue(planetIndex, out var map))
        {
            map = new Dictionary<string, double>();
            mods[planetIndex] = map;
        }
        double cur = map.TryGetValue(key, out double v) ? v : 1.0;
        double factor = reduceBuy ? 1.0 - percent / 100.0 : 1.0 + percent / 100.0;
        map[key] = Math.Clamp(cur * factor, MinMultiplier, MaxMultiplier);
    }

    /// <summary>Сбросить все модификаторы цен (новая игра).</summary>
    public void ClearModifiers()
    {
        _buyMods.Clear();
        _sellMods.Clear();
    }

    /// <summary>Копия модификаторов цен покупки для сохранения.</summary>
    public Dictionary<int, Dictionary<string, double>> SnapshotBuyModifiers() => CloneMods(_buyMods);

    /// <summary>Копия модификаторов цен продажи для сохранения.</summary>
    public Dictionary<int, Dictionary<string, double>> SnapshotSellModifiers() => CloneMods(_sellMods);

    /// <summary>Восстановить модификаторы цен из сохранения.</summary>
    public void RestoreModifiers(Dictionary<int, Dictionary<string, double>>? buy, Dictionary<int, Dictionary<string, double>>? sell)
    {
        _buyMods.Clear();
        _sellMods.Clear();
        if (buy != null)
            foreach (var kv in buy) _buyMods[kv.Key] = new Dictionary<string, double>(kv.Value);
        if (sell != null)
            foreach (var kv in sell) _sellMods[kv.Key] = new Dictionary<string, double>(kv.Value);
    }

    private static Dictionary<int, Dictionary<string, double>> CloneMods(Dictionary<int, Dictionary<string, double>> src)
    {
        var copy = new Dictionary<int, Dictionary<string, double>>();
        foreach (var kv in src) copy[kv.Key] = new Dictionary<string, double>(kv.Value);
        return copy;
    }

    /// <summary>Проверка: торговец оказывается агентом космополиции под прикрытием (5%).</summary>
    public bool RollUndercoverAgent(Random rng) => rng.NextDouble() < UndercoverAgentChance;

    /// <summary>
    /// Шанс успеха запугивания пистолетом: 95% базово, каждые 2% изменения цены снижают шанс на 1%.
    /// Chance = Math.Clamp(95 - (percent / 2), 5, 95).
    /// </summary>
    public static int PistolSuccessChance(int percent) => Math.Clamp(95 - (percent / 2), 5, 95);

    /// <summary>Порог гибели в перестрелке с торговцем (40%).</summary>
    public const double ShootoutDeathChance = 0.40;

    /// <summary>Ходы блокировки планеты: при тревоге торговца (вариант А) и после перестрелки (вариант Б).</summary>
    public const int AlarmBlockTurns = 8;
    public const int ShootoutBlockTurns = 20;

    /// <summary>Длительность погони космополиции в ходах.</summary>
    public const int PursuitTurns = 15;

    /// <summary>Секунды, которые игрок может находиться на планете во время розыска, прежде чем его настигнет полиция.</summary>
    public const int PursuitStaySeconds = 60;

    /// <summary>Вид спецпредмета по имени товара (или None для обычного товара).</summary>
    public SpecialKind GetSpecialKind(string name)
    {
        foreach (var s in Specials)
            if (s.Name == name) return s.Kind;
        return SpecialKind.None;
    }

    public SpecialOffer? FindSpecial(string name)
    {
        foreach (var s in Specials)
            if (s.Name == name) return s;
        return null;
    }

    // У каждой планеты 1-2 «дешёвых» и 1-2 «дорогих» товара — смысл летать.
    private static readonly (string[] Cheap, string[] Expensive)[] PlanetTraits =
    {
        (new[] { "Руда", "Лёд" },            new[] { "Кристаллы" }),
        (new[] { "Кристаллы" },              new[] { "Медикаменты" }),
        (new[] { "Запчасти", "Канистра топлива" }, new[] { "Лёд" }),
        (new[] { "Медикаменты", "Лёд" },     new[] { "Руда" }),
        (new[] { "Канистра топлива" },       new[] { "Запчасти" }),
    };

    /// <summary>Сгенерировать цены и остатки для планеты.</summary>
    public MarketItem[] GeneratePrices(int planetIndex, int seed)
    {
        var rnd = new Random(seed * 31 + planetIndex * 7919);
        var traits = PlanetTraits[((planetIndex % PlanetTraits.Length) + PlanetTraits.Length) % PlanetTraits.Length];

        var result = new List<MarketItem>();
        foreach (var p in Products)
        {
            double factor = 0.7 + rnd.NextDouble() * 0.6; // 0.7 .. 1.3
            if (traits.Cheap.Contains(p.Name)) factor *= 0.75;
            if (traits.Expensive.Contains(p.Name)) factor *= 1.35;

            int price = Math.Max(1, (int)Math.Round(p.BasePrice * factor));
            // Модификатор от запугивания (пистолет) действует только на обычные товары.
            double buyMult = GetBuyMultiplier(planetIndex, p.Name);
            if (Math.Abs(buyMult - 1.0) > 1e-9) price = Math.Max(1, (int)Math.Round(price * buyMult));
            int stock = 5 + rnd.Next(15);

            result.Add(new MarketItem { Product = p, Price = price, Stock = stock });
        }

        // Спецпредметы: каждый появляется независимо с заданным шансом.
        foreach (var sp in Specials)
        {
            if (rnd.NextDouble() < sp.Chance)
            {
                result.Add(new MarketItem
                {
                    Product = new Product { Name = sp.Name, BasePrice = sp.Price, Icon = sp.Icon },
                    Price = sp.Price,
                    Stock = 1,
                    IsSpecial = true
                });
            }
        }

        return result.ToArray();
    }

    /// <summary>Цена продажи игроком на этой планете (обычно ниже цены покупки).</summary>
    public int GetSellPrice(MarketItem item, int planetIndex)
    {
        // Спецпредметы не «перепродаются» с наценкой — только возврат 80% стоимости.
        if (item.IsSpecial) return Math.Max(1, (int)Math.Round(item.Price * 0.8));
        double factor = 0.8 + ((planetIndex * 17) % 5) * 0.01; // 0.80 .. 0.84
        double sellMult = GetSellMultiplier(planetIndex, item.Product.Name);
        return Math.Max(1, (int)Math.Round(item.Price * factor * sellMult));
    }

    /// <summary>
    /// Купить спецпредмет по имени (его может не быть в текущем ассортименте).
    /// Спецпредмет занимает 1 единицу трюма.
    /// </summary>
    public bool BuySpecial(Ship ship, string name, out string message)
    {
        var offer = FindSpecial(name);
        if (offer == null) { message = $"«{name}» не является спецпредметом."; return false; }
        if (ship.Credits < offer.Price) { message = $"Не хватает кредитов: нужно {offer.Price} кр, есть {ship.Credits} кр."; return false; }
        if (ship.CargoFree < 1) { message = "В трюме нет места (спецпредмет занимает 1 единицу трюма)."; return false; }

        ship.Spend(offer.Price);
        ship.AddCargo(offer.Name, 1, offer.Price);
        message = $"Куплено: {offer.Name} за {offer.Price} кр.";
        return true;
    }

    /// <summary>Подсказка для UI: «дёшево» / «дорого» / «обычно».</summary>
    public string GetDemandHint(int planetIndex, string product)
    {
        if (FindSpecial(product) != null) return "спецпредмет";
        var traits = PlanetTraits[((planetIndex % PlanetTraits.Length) + PlanetTraits.Length) % PlanetTraits.Length];
        if (traits.Cheap.Contains(product)) return "дёшево";
        if (traits.Expensive.Contains(product)) return "дорого";
        return "обычно";
    }

    /// <summary>Купить qty единиц товара. Проверяет кредиты, трюм и остаток Stock.</summary>
    public bool Buy(Ship ship, MarketItem item, int qty)
    {
        if (qty <= 0) return false;
        if (item.Stock < qty) return false;
        if (ship.CargoFree < qty) return false;

        int cost = item.Price * qty;
        if (!ship.Spend(cost)) return false;

        if (!ship.AddCargo(item.Product.Name, qty, item.Price))
        {
            ship.Earn(cost); // откат, если что-то пошло не так
            return false;
        }
        item.Stock -= qty;
        return true;
    }

    /// <summary>Продать qty единиц товара с корабля по базовой ставке ~82%.</summary>
    public bool Sell(Ship ship, MarketItem item, int qty) => Sell(ship, item, qty, -1);

    /// <summary>Продать с учётом планеты (цена = GetSellPrice). planetIndex &lt; 0 — базовая ставка.</summary>
    public bool Sell(Ship ship, MarketItem item, int qty, int planetIndex)
    {
        if (qty <= 0) return false;
        if (ship.GetQty(item.Product.Name) < qty) return false;

        int unit = planetIndex >= 0
            ? GetSellPrice(item, planetIndex)
            : Math.Max(1, (int)Math.Round(item.Price * 0.82));
        int income = unit * qty;

        if (!ship.RemoveCargo(item.Product.Name, qty)) return false;
        ship.Earn(income);
        item.Stock += qty;
        return true;
    }
}
