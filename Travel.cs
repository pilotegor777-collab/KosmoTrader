namespace KosmoTrader;

public class Planet
{
    public string Name { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public string SpriteKey { get; set; } = "";
    public string Description { get; set; } = "";
    public double DangerLevel { get; set; } = 0.5;   // 0..1, влияет на шанс событий
}

public class TravelResult
{
    public bool Success { get; set; }
    public double FuelSpent { get; set; }
    public int FromPlanet { get; set; }
    public int ToPlanet { get; set; }
    public string Message { get; set; } = "";
}

/// <summary>
/// Модуль 3. Карта планет, расчёт расстояний, перелёты и расход топлива.
/// </summary>
public class Travel
{
    public List<Planet> Planets { get; } = new()
    {
        new Planet { Name = "Терис",      X = 120, Y = 300, SpriteKey = "planet_0", DangerLevel = 0.25, Description = "Родной мир. Спокойный рынок." },
        new Planet { Name = "Крион",      X = 320, Y = 180, SpriteKey = "planet_1", DangerLevel = 0.45, Description = "Ледяной мир и добыча кристаллов." },
        new Planet { Name = "Геста",      X = 500, Y = 320, SpriteKey = "planet_2", DangerLevel = 0.60, Description = "Промышленная планета, много запчастей." },
        new Planet { Name = "Вулкан-9",   X = 660, Y = 200, SpriteKey = "planet_3", DangerLevel = 0.85, Description = "Опасный лавовый мир, много пиратов." },
        new Planet { Name = "Океания",    X = 400, Y = 420, SpriteKey = "planet_4", DangerLevel = 0.35, Description = "Океанический мир, медикаменты и топливо." },
    };

    public int CurrentPlanet { get; set; }

    /// <summary>Сколько ходов осталось планете быть закрытой (индекс планеты -> ходы).</summary>
    public Dictionary<int, int> BlockedTurns { get; } = new();

    /// <summary>Сколько ходов планете быть закрытой (0 — открыта).</summary>
    public int GetBlockedTurns(int planetIndex) =>
        BlockedTurns.TryGetValue(planetIndex, out int t) ? Math.Max(0, t) : 0;

    public bool IsBlocked(int planetIndex) => GetBlockedTurns(planetIndex) > 0;

    /// <summary>Закрыть планету на turns ходов (если уже закрыта — берётся максимум).</summary>
    public void BlockPlanet(int planetIndex, int turns)
    {
        if (turns <= 0) return;
        BlockedTurns[planetIndex] = Math.Max(GetBlockedTurns(planetIndex), turns);
    }

    /// <summary>Открыть планету досрочно.</summary>
    public void UnblockPlanet(int planetIndex) => BlockedTurns.Remove(planetIndex);

    /// <summary>Прошёл один ход: уменьшить счётчики блокировок.</summary>
    public void TickBlocked()
    {
        if (BlockedTurns.Count == 0) return;
        foreach (var key in BlockedTurns.Keys.ToList())
        {
            int left = BlockedTurns[key] - 1;
            if (left <= 0) BlockedTurns.Remove(key);
            else BlockedTurns[key] = left;
        }
    }

    /// <summary>Ближайшая (по топливу) доступная планета, не равная exclude. -1 — такой нет.</summary>
    public int FindNearestAvailable(int exclude)
    {
        int best = -1;
        double bestCost = double.MaxValue;
        for (int i = 0; i < Planets.Count; i++)
        {
            if (i == exclude || IsBlocked(i)) continue;
            double c = FuelCost(exclude, i);
            if (c < bestCost) { bestCost = c; best = i; }
        }
        return best;
    }

    public Planet Current => Planets[CurrentPlanet];

    /// <summary>Евклидово расстояние между планетами (в пикселях карты).</summary>
    public double Distance(int from, int to)
    {
        var a = Planets[from];
        var b = Planets[to];
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Расход топлива: расстояние * 0.05, округление вверх.</summary>
    public double FuelCost(int from, int to)
    {
        if (from == to) return 0;
        return Math.Ceiling(Distance(from, to) * 0.05);
    }

    /// <summary>Можно ли лететь: хватает топлива и не тот же мир.</summary>
    public bool CanTravel(Ship ship, int to, out string reason)
    {
        if (to < 0 || to >= Planets.Count) { reason = "Такой планеты нет"; return false; }
        if (to == CurrentPlanet) { reason = "Вы уже здесь"; return false; }
        int blocked = GetBlockedTurns(to);
        if (blocked > 0) { reason = $"Планета {Planets[to].Name} закрыта для перелётов и торговли ещё на {blocked} ход(ов)"; return false; }
        double cost = FuelCost(CurrentPlanet, to);
        if (ship.Fuel < cost) { reason = $"Недостаточно топлива (нужно {cost:0}, есть {ship.Fuel:0})"; return false; }
        reason = "";
        return true;
    }

    /// <summary>Выполнить перелёт: списать топливо и сменить планету.</summary>
    public TravelResult Fly(Ship ship, int to)
    {
        int from = CurrentPlanet;
        if (!CanTravel(ship, to, out var reason))
            return new TravelResult { Success = false, FromPlanet = from, ToPlanet = to, Message = reason };

        double cost = FuelCost(from, to);
        ship.SpendFuel(cost);
        CurrentPlanet = to;
        return new TravelResult
        {
            Success = true,
            FuelSpent = cost,
            FromPlanet = from,
            ToPlanet = to,
            Message = $"Перелёт на {Planets[to].Name}: потрачено {cost:0} топлива."
        };
    }

    /// <summary>
    /// Принудительный перелёт (выдворение с закрытой планеты): без проверки топлива и блокировок.
    /// Топливо списывается, но не ниже нуля.
    /// </summary>
    public TravelResult ForceFly(Ship ship, int to)
    {
        int from = CurrentPlanet;
        if (to < 0 || to >= Planets.Count || to == from)
            return new TravelResult { Success = false, FromPlanet = from, ToPlanet = to, Message = "Перелёт невозможен." };

        double cost = FuelCost(from, to);
        double spent = Math.Min(ship.Fuel, cost);
        ship.SpendFuel(spent);
        CurrentPlanet = to;
        return new TravelResult
        {
            Success = true,
            FuelSpent = spent,
            FromPlanet = from,
            ToPlanet = to,
            Message = $"Принудительный перелёт на {Planets[to].Name}."
        };
    }
}
