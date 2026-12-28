using System.Text.Json;

namespace KosmoTrader;

/// <summary>Состояние игры для сохранения в JSON.</summary>
public class GameState
{
    public string CaptainName { get; set; } = "";
    public int Credits { get; set; }
    public double Fuel { get; set; }
    public int Hull { get; set; }
    public int Shield { get; set; }
    public int CargoCapacity { get; set; } = 20;
    public int CurrentPlanet { get; set; }
    public int Turns { get; set; }
    public List<CargoItem> Cargo { get; set; } = new();
    public DateTime SavedAt { get; set; }

    // ---------- Розыск космополиции и блокировки планет ----------
    /// <summary>Сколько ходов осталось погоне космополиции (0 — розыска нет).</summary>
    public int PursuitTurns { get; set; }
    /// <summary>Планета -> сколько ходов она закрыта для перелётов и торговли.</summary>
    public Dictionary<int, int> BlockedTurns { get; set; } = new();
    /// <summary>Модификаторы цен покупки после запугивания: планета -> товар -> множитель.</summary>
    public Dictionary<int, Dictionary<string, double>> BuyModifiers { get; set; } = new();
    /// <summary>Модификаторы цен продажи после запугивания: планета -> товар -> множитель.</summary>
    public Dictionary<int, Dictionary<string, double>> SellModifiers { get; set; } = new();
}

public class HighScore
{
    public string CaptainName { get; set; } = "";
    public int Credits { get; set; }
    public int Turns { get; set; }
    public DateTime Date { get; set; }
}

/// <summary>
/// Модуль 5. Сохранение/загрузка прогресса в JSON-файл и таблица рекордов.
/// Все ошибки IO/JSON перехватываются — игра не падает.
/// </summary>
public class Storage
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string SavesDir { get; }
    public string SavePath { get; }
    public string RecordsPath { get; }

    public Storage()
    {
        // Рядом с exe: <папка приложения>/saves/save.json и records.json
        string baseDir = AppContext.BaseDirectory;
        SavesDir = Path.Combine(baseDir, "saves");
        SavePath = Path.Combine(SavesDir, "save.json");
        RecordsPath = Path.Combine(baseDir, "records.json");
    }

    public bool HasSave() => File.Exists(SavePath);

    /// <summary>
    /// Сохранить игру. Возвращает true при успехе.
    /// Доп. состояние (розыск, блокировки, модификаторы цен) передаётся опционально.
    /// </summary>
    public bool SaveGame(Ship ship, int currentPlanet, int turns,
        int pursuitTurns = 0,
        Dictionary<int, int>? blockedTurns = null,
        Dictionary<int, Dictionary<string, double>>? buyModifiers = null,
        Dictionary<int, Dictionary<string, double>>? sellModifiers = null)
    {
        try
        {
            Directory.CreateDirectory(SavesDir);
            var state = new GameState
            {
                CaptainName = ship.CaptainName,
                Credits = ship.Credits,
                Fuel = ship.Fuel,
                Hull = ship.Hull,
                Shield = ship.Shield,
                CargoCapacity = ship.CargoCapacity,
                CurrentPlanet = currentPlanet,
                Turns = turns,
                Cargo = ship.Cargo.Select(c => new CargoItem { Name = c.Name, Qty = c.Qty, BuyPrice = c.BuyPrice }).ToList(),
                SavedAt = DateTime.Now,
                PursuitTurns = Math.Max(0, pursuitTurns),
                BlockedTurns = blockedTurns != null ? new Dictionary<int, int>(blockedTurns) : new Dictionary<int, int>(),
                BuyModifiers = buyModifiers != null ? CloneMods(buyModifiers) : new Dictionary<int, Dictionary<string, double>>(),
                SellModifiers = sellModifiers != null ? CloneMods(sellModifiers) : new Dictionary<int, Dictionary<string, double>>(),
            };
            string json = JsonSerializer.Serialize(state, Options);
            File.WriteAllText(SavePath, json);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Dictionary<int, Dictionary<string, double>> CloneMods(Dictionary<int, Dictionary<string, double>> src)
    {
        var copy = new Dictionary<int, Dictionary<string, double>>();
        foreach (var kv in src)
            if (kv.Value != null) copy[kv.Key] = new Dictionary<string, double>(kv.Value);
        return copy;
    }

    /// <summary>Загрузить игру. Возвращает null, если файла нет или JSON битый.</summary>
    public GameState? LoadGame()
    {
        try
        {
            if (!File.Exists(SavePath)) return null;
            string json = File.ReadAllText(SavePath);
            var state = JsonSerializer.Deserialize<GameState>(json, Options);
            if (state == null || string.IsNullOrEmpty(state.CaptainName)) return null;
            state.Cargo ??= new List<CargoItem>();
            if (state.CargoCapacity < 1) state.CargoCapacity = 20; // старые сохранения без поля
            state.BlockedTurns ??= new Dictionary<int, int>();
            state.BuyModifiers ??= new Dictionary<int, Dictionary<string, double>>();
            state.SellModifiers ??= new Dictionary<int, Dictionary<string, double>>();
            if (state.PursuitTurns < 0) state.PursuitTurns = 0;
            return state;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Прочитать таблицу рекордов (топ-10 по кредитам).</summary>
    public List<HighScore> LoadRecords()
    {
        try
        {
            if (!File.Exists(RecordsPath)) return new List<HighScore>();
            string json = File.ReadAllText(RecordsPath);
            var list = JsonSerializer.Deserialize<List<HighScore>>(json, Options);
            return list ?? new List<HighScore>();
        }
        catch
        {
            return new List<HighScore>();
        }
    }

    /// <summary>Добавить рекорд и сохранить топ-10.</summary>
    public void AddRecord(HighScore score)
    {
        try
        {
            var list = LoadRecords();
            list.Add(score);
            list = list.OrderByDescending(s => s.Credits).ThenBy(s => s.Turns).Take(10).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(RecordsPath)!);
            File.WriteAllText(RecordsPath, JsonSerializer.Serialize(list, Options));
        }
        catch
        {
            // рекорды не критичны для игры
        }
    }
}
