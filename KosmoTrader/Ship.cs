namespace KosmoTrader;

/// <summary>
/// Одна строка трюма: товар, количество и цена, по которой он был куплен.
/// </summary>
public class CargoItem
{
    public string Name { get; set; } = "";
    public int Qty { get; set; }
    public int BuyPrice { get; set; }
}

/// <summary>
/// Модуль 1. Данные корабля: имя капитана, кредиты, топливо, прочность, трюм.
/// Модуль полностью независим от остальных и не знает о рыночных ценах.
/// </summary>
public class Ship
{
    public string CaptainName { get; set; } = "Капитан";

    public int Credits { get; set; } = 500;

    public int MaxFuel { get; set; } = 100;
    public double Fuel { get; set; } = 100;

    public int MaxHull { get; set; } = 100;
    public int Hull { get; set; } = 100;

    /// <summary>Энергетический щит: отдельное поле поверх корпуса. Ремонтом не восстанавливается.</summary>
    public int MaxShield { get; set; } = 50;
    public int Shield { get; set; } = 0;

    /// <summary>Максимальная вместимость трюма (улучшение хранилища не может её превысить).</summary>
    public const int MaxCargoCapacity = 50;
    public int CargoCapacity { get; set; } = 20;

    public List<CargoItem> Cargo { get; } = new();

    // ---------- Свойства состояния ----------

    public int CargoUsed
    {
        get
        {
            int used = 0;
            foreach (var c in Cargo) used += c.Qty;
            return used;
        }
    }

    public int CargoFree => CargoCapacity - CargoUsed;

    public double FuelPercent => MaxFuel <= 0 ? 0 : Fuel / MaxFuel;

    public double HullPercent => MaxHull <= 0 ? 0 : (double)Hull / MaxHull;

    public double ShieldPercent => MaxShield <= 0 ? 0 : (double)Shield / MaxShield;

    public double CargoPercent => CargoCapacity <= 0 ? 0 : (double)CargoUsed / CargoCapacity;

    public bool IsDestroyed => Hull <= 0;

    // ---------- Трюм ----------

    /// <summary>Добавить товар. Возвращает false, если не влезает в трюм или qty <= 0.</summary>
    public bool AddCargo(string name, int qty, int price)
    {
        if (qty <= 0) return false;
        if (qty > CargoFree) return false;

        var existing = Cargo.FirstOrDefault(c => c.Name == name);
        if (existing != null)
        {
            // Пересчитываем среднюю цену покупки.
            int totalQty = existing.Qty + qty;
            existing.BuyPrice = (existing.BuyPrice * existing.Qty + price * qty) / totalQty;
            existing.Qty = totalQty;
        }
        else
        {
            Cargo.Add(new CargoItem { Name = name, Qty = qty, BuyPrice = price });
        }
        return true;
    }

    /// <summary>Убрать товар. Возвращает false, если столько нет в трюме.</summary>
    public bool RemoveCargo(string name, int qty)
    {
        if (qty <= 0) return false;
        var item = Cargo.FirstOrDefault(c => c.Name == name);
        if (item == null || item.Qty < qty) return false;

        item.Qty -= qty;
        if (item.Qty == 0) Cargo.Remove(item);
        return true;
    }

    public int GetQty(string name)
    {
        var item = Cargo.FirstOrDefault(c => c.Name == name);
        return item?.Qty ?? 0;
    }

    /// <summary>Стоимость всего трюма по переданной таблице цен (для рекордов/оценки).</summary>
    public int CargoValue(Func<string, int> priceOf)
    {
        int sum = 0;
        foreach (var c in Cargo) sum += c.Qty * priceOf(c.Name);
        return sum;
    }

    // ---------- Топливо ----------

    public void SpendFuel(double amount)
    {
        if (amount <= 0) return;
        Fuel = Math.Max(0, Fuel - amount);
    }

    public void Refuel(double amount)
    {
        if (amount <= 0) return;
        Fuel = Math.Min(MaxFuel, Fuel + amount);
    }

    // ---------- Щит ----------

    /// <summary>
    /// Добавить очки щита (энергетический щит). Не накапливается сверх MaxShield.
    /// Возвращает фактически добавленное количество.
    /// </summary>
    public int AddShield(int amount)
    {
        if (amount <= 0) return 0;
        int before = Shield;
        Shield = Math.Min(MaxShield, Shield + amount);
        return Shield - before;
    }

    // ---------- Прочность ----------

    /// <summary>
    /// Урон: сначала снимается со щита, остаток уходит в корпус.
    /// Возвращает урон, ушедший именно в корпус.
    /// </summary>
    public int Damage(int amount)
    {
        if (amount <= 0) return 0;
        int toHull = amount;
        if (Shield > 0)
        {
            int absorbed = Math.Min(Shield, amount);
            Shield -= absorbed;
            toHull -= absorbed;
        }
        Hull = Math.Max(0, Hull - toHull);
        return toHull;
    }

    /// <summary>Ремонт корпуса. Щит ремонтом не восстанавливается (см. AddShield).</summary>
    public void Repair(int amount)
    {
        if (amount <= 0) return;
        Hull = Math.Min(MaxHull, Hull + amount);
    }

    // ---------- Вместимость трюма ----------

    /// <summary>Улучшение хранилища: +amount к вместимости, не выше MaxCargoCapacity.</summary>
    public bool UpgradeCargo(int amount)
    {
        if (amount <= 0) return false;
        if (CargoCapacity >= MaxCargoCapacity) return false;
        CargoCapacity = Math.Min(MaxCargoCapacity, CargoCapacity + amount);
        return true;
    }

    // ---------- Кредиты ----------

    public bool Spend(int amount)
    {
        if (amount < 0) return false;
        if (Credits < amount) return false;
        Credits -= amount;
        return true;
    }

    public void Earn(int amount)
    {
        if (amount > 0) Credits += amount;
    }

    /// <summary>Сброс к стартовым значениям.</summary>
    public void Reset(string captainName)
    {
        CaptainName = captainName;
        Credits = 500;
        Fuel = MaxFuel;
        Hull = MaxHull;
        Shield = 0;
        CargoCapacity = 20;
        Cargo.Clear();
    }
}
