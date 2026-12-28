namespace KosmoTrader;

public enum EventType
{
    None,
    Pirates,
    FoundCargo,
    MeteorShower,
    RepairStation,
    Trader,
    PoliceIntercept
}

public class SpaceEvent
{
    public EventType Type { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int CreditsDelta { get; set; }
    public int HullDelta { get; set; }
    public int FuelDelta { get; set; }
    public string CargoName { get; set; } = "";
    public int CargoQty { get; set; }
}

/// <summary>
/// Модуль 4. Случайные события при перелёте: пираты, найденный груз,
/// метеоритный дождь, ремонтная станция, торговец.
/// </summary>
public class SpaceEvents
{
    private static readonly string[] LootGoods = { "Руда", "Лёд", "Канистра топлива", "Запчасти", "Кристаллы", "Медикаменты" };

    public Random Rng { get; set; } = new();

    /// <summary>
    /// Разбросать событие в полёте. Вероятность и тип зависят от DangerLevel планеты назначения.
    /// </summary>
    public SpaceEvent Roll(int fromPlanet, int toPlanet, Ship ship)
    {
        double danger = 0.5;
        if (toPlanet >= 0 && toPlanet < PlanetsDanger.Length) danger = PlanetsDanger[toPlanet];

        // Шанс события ~50% +- danger
        double chance = 0.45 + danger * 0.25;
        if (Rng.NextDouble() > chance)
            return new SpaceEvent { Type = EventType.None, Title = "Тихий полёт", Description = "Всё прошло спокойно." };

        // Взвешенный выбор типа
        double roll = Rng.NextDouble();
        EventType type;
        if (roll < 0.25) type = EventType.Pirates;
        else if (roll < 0.45) type = EventType.FoundCargo;
        else if (roll < 0.65) type = EventType.MeteorShower;
        else if (roll < 0.80) type = EventType.RepairStation;
        else type = EventType.Trader;

        return BuildEvent(type, danger, ship);
    }

    /// <summary>
    /// Конкретное событие для планеты назначения (для сканера: заранее раскрыть, что ждёт в полёте).
    /// Возвращает либо EventType.None («тихий полёт»), либо одно из событий с уже разыгранными параметрами.
    /// </summary>
    public SpaceEvent RollConcrete(int toPlanet, Ship ship)
    {
        double danger = 0.5;
        if (toPlanet >= 0 && toPlanet < PlanetsDanger.Length) danger = PlanetsDanger[toPlanet];

        double chance = 0.45 + danger * 0.25;
        if (Rng.NextDouble() > chance)
            return new SpaceEvent { Type = EventType.None, Title = "Тихий полёт", Description = "Всё прошло спокойно." };

        double roll = Rng.NextDouble();
        EventType type;
        if (roll < 0.25) type = EventType.Pirates;
        else if (roll < 0.45) type = EventType.FoundCargo;
        else if (roll < 0.65) type = EventType.MeteorShower;
        else if (roll < 0.80) type = EventType.RepairStation;
        else type = EventType.Trader;

        return BuildEvent(type, danger, ship);
    }

    /// <summary>Короткое описание события (для сканера: «что ждёт в полёте»).</summary>
    public static string ShortName(SpaceEvent ev)
    {
        return ev.Type switch
        {
            EventType.None => "Тихий полёт (событий не будет)",
            EventType.Pirates => "Пираты",
            EventType.FoundCargo => "Найден груз",
            EventType.MeteorShower => "Метеоритный дождь",
            EventType.RepairStation => "Ремонтная станция",
            EventType.Trader => "Бродячий торговец",
            EventType.PoliceIntercept => "Перехват космополиции",
            _ => ev.Title
        };
    }

    // ---------- Погоня космополиции ----------

    /// <summary>Шанс перехвата корабля космополицией во время розыска при перелёте (35%).</summary>
    public const double PursuitInterceptChance = 0.35;

    /// <summary>
    /// Перелёт во время розыска: с шансом 35% космополиция перехватывает корабль и наносит 15–30 урона.
    /// Возвращает null, если перехвата не случилось.
    /// </summary>
    public SpaceEvent? RollPursuitIntercept(Ship ship)
    {
        if (Rng.NextDouble() >= PursuitInterceptChance) return null;

        int dmg = 15 + Rng.Next(16); // 15..30
        return new SpaceEvent
        {
            Type = EventType.PoliceIntercept,
            Title = "Перехват космополиции!",
            HullDelta = -dmg,
            Description = $"Патрульный корабль космополиции открыл огонь: прочность -{dmg}."
        };
    }

    // Заполняется из Travel.Planets в MainForm через SetDangers, либо значения по умолчанию.
    private double[] PlanetsDanger = { 0.25, 0.45, 0.60, 0.85, 0.35 };

    public void SetDangers(double[] dangers)
    {
        if (dangers != null && dangers.Length > 0) PlanetsDanger = dangers;
    }

    private SpaceEvent BuildEvent(EventType type, double danger, Ship ship)
    {
        var ev = new SpaceEvent { Type = type };

        switch (type)
        {
            case EventType.Pirates:
                ev.Title = "Пираты!";
                int dmg = 10 + Rng.Next(20);
                int extort = 30 + Rng.Next(60);
                ev.HullDelta = -dmg;
                ev.CreditsDelta = -extort;
                ev.Description = $"Пираты атакуют: прочность -{dmg}, откуп -{extort} кредитов.";
                break;

            case EventType.FoundCargo:
                string loot = LootGoods[Rng.Next(LootGoods.Length)];
                int qty = 1 + Rng.Next(3);
                ev.Title = "Найден груз";
                ev.CargoName = loot;
                ev.CargoQty = qty;
                ev.Description = $"В обломках найдено: {loot} x{qty}.";
                break;

            case EventType.MeteorShower:
                int mdmg = 5 + Rng.Next(15);
                int mfuel = 3 + Rng.Next(8);
                ev.Title = "Метеоритный дождь";
                ev.HullDelta = -mdmg;
                ev.FuelDelta = -mfuel;
                ev.Description = $"Пробоина: прочность -{mdmg}, утечка топлива -{mfuel}.";
                break;

            case EventType.RepairStation:
                int rep = 20 + Rng.Next(15);
                ev.Title = "Ремонтная станция";
                ev.HullDelta = rep;
                ev.Description = $"Дроиды-ремонтники залатали корпус: прочность +{rep}.";
                break;

            case EventType.Trader:
                int bonus = 40 + Rng.Next(60);
                ev.Title = "Бродячий торговец";
                ev.CreditsDelta = bonus;
                ev.Description = $"Торговец купил старьё за {bonus} кредитов.";
                break;
        }
        return ev;
    }

    /// <summary>Применить эффект события к кораблю и вернуть текст для UI.</summary>
    public string Apply(SpaceEvent ev, Ship ship)
    {
        if (ev == null || ev.Type == EventType.None)
            return ev?.Description ?? "Ничего не произошло.";

        if (ev.CreditsDelta < 0) ship.Spend(-ev.CreditsDelta);
        else if (ev.CreditsDelta > 0) ship.Earn(ev.CreditsDelta);

        if (ev.HullDelta < 0) ship.Damage(-ev.HullDelta);
        else if (ev.HullDelta > 0) ship.Repair(ev.HullDelta);

        if (ev.FuelDelta < 0) ship.SpendFuel(-ev.FuelDelta);
        else if (ev.FuelDelta > 0) ship.Refuel(ev.FuelDelta);

        if (!string.IsNullOrEmpty(ev.CargoName) && ev.CargoQty > 0)
        {
            int free = ship.CargoFree;
            int take = Math.Min(free, ev.CargoQty);
            if (take > 0) ship.AddCargo(ev.CargoName, take, 0);
            if (take < ev.CargoQty)
                ev.Description += $" (в трюм влезло только {take})";
        }

        return $"{ev.Title}: {ev.Description}";
    }
}
