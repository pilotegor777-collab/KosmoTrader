using System.Drawing;
using System.Drawing.Drawing2D;

namespace KosmoTrader;

/// <summary>
/// Главная форма: только кнопки, таймер анимации и отрисовка.
/// Вся логика — в модулях Ship, Market, Travel, SpaceEvents, Storage.
/// </summary>
public partial class MainForm : Form
{
    // ---------- Модули ----------
    private readonly Ship _ship = new();
    private readonly Market _market = new();
    private readonly Travel _travel = new();
    private readonly SpaceEvents _events = new();
    private readonly Storage _storage = new();
    private Dictionary<string, Bitmap> _sprites = new();

    private MarketItem[] _marketItems = Array.Empty<MarketItem>();
    private int _turns = 0;
    private bool _flying = false;
    private int _flyProgress = 0;
    private int _flyTarget = -1;
    private int _flyFrom = -1;
    private SpaceEvent? _pendingEvent = null;
    private bool _gameOver = false;

    // ---------- Сканер ----------
    // Заранее раскрытое событие: (планета назначения) -> событие, которое сработает при полёте на неё.
    private int _scannedPlanet = -1;
    private SpaceEvent? _scannedEvent = null;

    // ---------- Пауза ----------
    private bool _paused = false;
    private Panel? _pausePanel = null;

    // ---------- Розыск космополиции / блокировки / агенты ----------
    private int _pursuitTurns = 0;                       // осталось ходов погони (0 — розыска нет)
    private bool _agentArmed = false;                    // торговец на текущей планете — агент под прикрытием
    private int _staySecondsLeft = 0;                    // обратный отсчёт 60 с на планете во время розыска
    private bool _pursuitAtDeparture = false;            // был ли розыск в момент вылета (для отрисовки погони)
    private readonly System.Windows.Forms.Timer _stayTimer = new() { Interval = 1000 };

    // ---------- Анимация ----------
    private readonly System.Windows.Forms.Timer _animTimer = new() { Interval = 60 };
    private int _frame = 0;

    // ---------- UI ----------
    // Сцена — панель с двойной буферизацией, чтобы не мерцала при анимации.
    private sealed class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            UpdateStyles();
        }
    }

    // Геометрия раскладки (в логических пикселях)
    private const int Pad = 10;
    private const int RightPanelWidth = 560;
    private const int StatusHeight = 120;
    private const int ButtonsHeight = 105;

    private readonly BufferedPanel _scene = new();
    private readonly TextBox _txtStatus = new();
    private readonly Label _lblMarket = new();
    private readonly Label _lblCargo = new();
    private readonly Label _lblPlanets = new();
    private readonly ListBox _lstMarket = new();
    private readonly ListBox _lstCargo = new();
    private readonly ListBox _lstPlanets = new();
    private readonly Button _btnBuy = new();
    private readonly Button _btnSell = new();
    private readonly Button _btnFly = new();
    private readonly Button _btnRefuel = new();
    private readonly Button _btnRepair = new();
    private readonly Button _btnUse = new();
    // Кнопки меню паузы (Esc): создаются в BuildPauseMenu()
    private Button? _btnPauseSave;
    private Button? _btnPauseLoad;
    private Button? _btnPauseRecords;
    private Button? _btnPauseResume;
    private Button? _btnPauseNewGame;

    public MainForm()
    {
        Text = "Космический торговец";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(1000, 640);
        ClientSize = new Size(1600, 900);
        BackColor = Color.FromArgb(8, 10, 25);
        ForeColor = Color.FromArgb(220, 230, 255);
        Font = new Font("Consolas", 10f);
        KeyPreview = true;
        KeyDown += MainForm_KeyDown;

        // Стартовый размер 1600×900, но не больше рабочей области экрана
        // (на ноутбуках с 1366×768 / 1920×1080 с панелью задач окно не вылезет за экран).
        var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        int targetW = Math.Min(1600, workArea.Width);
        int targetH = Math.Min(900, workArea.Height);
        Size = new Size(Math.Max(targetW, MinimumSize.Width), Math.Max(targetH, MinimumSize.Height));
        Location = new Point(
            workArea.Left + Math.Max(0, (workArea.Width - Width) / 2),
            workArea.Top + Math.Max(0, (workArea.Height - Height) / 2));

        _sprites = SpriteGenerator.CreateAll();
        _events.SetDangers(_travel.Planets.Select(p => p.DangerLevel).ToArray());

        BuildUi();
        StartNewGame(prompt: true);
    }

    // =====================================================================
    //  UI
    // =====================================================================

    private void BuildUi()
    {
        SuspendLayout();

        // Левая часть — сцена (пиксель-арт). Тянется по ширине/высоте вместе с окном.
        _scene.Location = new Point(Pad, Pad);
        _scene.Size = new Size(620, 470);
        _scene.BackColor = Color.Black;
        _scene.BorderStyle = BorderStyle.FixedSingle;
        _scene.Paint += Scene_Paint;

        // Статусная строка под сценой — многострочный прокручиваемый лог (как страница в браузере).
        _txtStatus.Location = new Point(Pad, 485);
        _txtStatus.Size = new Size(620, StatusHeight);
        _txtStatus.ForeColor = Color.FromArgb(200, 230, 255);
        _txtStatus.BackColor = Color.FromArgb(10, 14, 34);
        _txtStatus.Font = new Font("Consolas", 10f);
        _txtStatus.Multiline = true;
        _txtStatus.ReadOnly = true;
        _txtStatus.WordWrap = true;
        _txtStatus.ScrollBars = ScrollBars.Vertical;
        _txtStatus.BorderStyle = BorderStyle.FixedSingle;
        _txtStatus.TabStop = false;
        _txtStatus.ShortcutsEnabled = true;

        // Правая панель — рынок, трюм, планеты, кнопки
        _lblMarket.Text = "РЫНОК (товар | цена | остаток)";
        _lblMarket.ForeColor = Color.FromArgb(120, 180, 255);
        _lblMarket.Font = new Font("Consolas", 9f, FontStyle.Bold);
        _lblMarket.TextAlign = ContentAlignment.MiddleLeft;
        _lstMarket.BackColor = Color.FromArgb(18, 22, 45);
        _lstMarket.ForeColor = Color.FromArgb(220, 230, 255);
        _lstMarket.BorderStyle = BorderStyle.FixedSingle;
        _lstMarket.DrawMode = DrawMode.OwnerDrawFixed;
        _lstMarket.ItemHeight = 22;
        _lstMarket.IntegralHeight = false;
        _lstMarket.DrawItem += ListBox_DrawItem;

        _lblCargo.Text = "ТРЮМ";
        _lblCargo.ForeColor = Color.FromArgb(120, 180, 255);
        _lblCargo.Font = new Font("Consolas", 9f, FontStyle.Bold);
        _lblCargo.TextAlign = ContentAlignment.MiddleLeft;
        _lstCargo.BackColor = Color.FromArgb(18, 22, 45);
        _lstCargo.ForeColor = Color.FromArgb(220, 230, 255);
        _lstCargo.BorderStyle = BorderStyle.FixedSingle;
        _lstCargo.DrawMode = DrawMode.OwnerDrawFixed;
        _lstCargo.ItemHeight = 22;
        _lstCargo.IntegralHeight = false;
        _lstCargo.DrawItem += ListBox_DrawItem;

        _lblPlanets.Text = "ПЛАНЕТЫ (куда лететь)";
        _lblPlanets.ForeColor = Color.FromArgb(120, 180, 255);
        _lblPlanets.Font = new Font("Consolas", 9f, FontStyle.Bold);
        _lblPlanets.TextAlign = ContentAlignment.MiddleLeft;
        _lstPlanets.BackColor = Color.FromArgb(18, 22, 45);
        _lstPlanets.ForeColor = Color.FromArgb(220, 230, 255);
        _lstPlanets.BorderStyle = BorderStyle.FixedSingle;
        _lstPlanets.IntegralHeight = false;

        // Кнопки (2 колонки × 3 ряда) — раскладка считается в LayoutUi()
        MakeButton(_btnBuy, "Купить", Buy_Click);
        MakeButton(_btnSell, "Продать", Sell_Click);
        MakeButton(_btnFly, "Лететь", Fly_Click);
        MakeButton(_btnRefuel, "Заправить", Refuel_Click);
        MakeButton(_btnRepair, "Ремонт", Repair_Click);
        MakeButton(_btnUse, "Использовать", Use_Click);

        // Кнопки меню паузы (Esc), включая «Новая игра»
        _btnPauseSave = new Button();
        MakeButton(_btnPauseSave, "Сохранить", Save_Click);
        _btnPauseLoad = new Button();
        MakeButton(_btnPauseLoad, "Загрузить", Load_Click);
        _btnPauseRecords = new Button();
        MakeButton(_btnPauseRecords, "Рекорды", Records_Click);
        _btnPauseNewGame = new Button();
        MakeButton(_btnPauseNewGame, "Новая игра", NewGame_Click);
        _btnPauseResume = new Button();
        MakeButton(_btnPauseResume, "Продолжить", (_, _) => SetPaused(false));
        _btnPauseSave.BackColor = Color.FromArgb(30, 45, 90);
        _btnPauseLoad.BackColor = Color.FromArgb(30, 45, 90);
        _btnPauseRecords.BackColor = Color.FromArgb(30, 45, 90);
        _btnPauseNewGame.BackColor = Color.FromArgb(30, 45, 90);
        _btnPauseResume.BackColor = Color.FromArgb(30, 60, 110);

        Controls.AddRange(new Control[] {
            _scene, _txtStatus, _lblMarket, _lstMarket, _lblCargo, _lstCargo, _lblPlanets, _lstPlanets,
            _btnBuy, _btnSell, _btnFly, _btnRefuel, _btnRepair, _btnUse
        });

        BuildPauseMenu();

        // Пропорциональное масштабирование при изменении размера окна (в т.ч. разворачивании на весь экран)
        Resize += (_, _) => LayoutUi();
        LayoutUi();

        ResumeLayout(false);

        _animTimer.Tick += AnimTimer_Tick;
        _animTimer.Start();
        _stayTimer.Tick += StayTimer_Tick;
    }

    /// <summary>
    /// Всплывающее меню паузы (Esc): Сохранить / Загрузить / Рекорды / Новая игра / Продолжить.
    /// Панель создаётся поверх формы и скрыта до нажатия Esc.
    /// </summary>
    private void BuildPauseMenu()
    {
        var panel = new Panel
        {
            Visible = false,
            BackColor = Color.FromArgb(18, 24, 50),
            BorderStyle = BorderStyle.FixedSingle
        };
        var title = new Label
        {
            Text = "ПАУЗА",
            ForeColor = Color.FromArgb(140, 190, 255),
            Font = new Font("Consolas", 16f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        };
        var hint = new Label
        {
            Text = "Esc — закрыть меню",
            ForeColor = Color.FromArgb(150, 170, 210),
            Font = new Font("Consolas", 9f),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        };
        panel.Controls.AddRange(new Control[] {
            title, hint, _btnPauseResume!, _btnPauseSave!, _btnPauseLoad!, _btnPauseRecords!, _btnPauseNewGame!
        });

        panel.Tag = new object[] { title, hint };
        Controls.Add(panel);
        panel.BringToFront();
        _pausePanel = panel;
    }

    private void MainForm_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            SetPaused(!_paused);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void SetPaused(bool paused)
    {
        _paused = paused;
        if (_pausePanel == null) return;

        _pausePanel.Visible = paused;
        // Пока меню открыто, основной таймер анимации не гоняет кадры (но игра не «теряет» состояние).
        if (paused) { _animTimer.Stop(); _stayTimer.Stop(); }
        else { _animTimer.Start(); if (_staySecondsLeft > 0 && _pursuitTurns > 0) _stayTimer.Start(); }

        // Блокируем элементы основного интерфейса на время паузы (чтобы их нельзя было нажать/изменить).
        SetMainUiEnabled(!paused);

        LayoutPauseMenu();
        if (paused)
        {
            _pausePanel.BringToFront();
            _btnPauseResume?.Focus();
        }
        else
        {
            UpdateButtons();
            _scene.Invalidate();
        }
    }

    private void SetMainUiEnabled(bool enabled)
    {
        _scene.Enabled = enabled;
        // Статусный лог не отключаем: его нужно свободно прокручивать даже при открытом меню паузы.
        _lstMarket.Enabled = enabled;
        _lstCargo.Enabled = enabled;
        _lstPlanets.Enabled = enabled;
        // Кнопки включает/выключает UpdateButtons() — он учитывает _paused, _flying и _gameOver.
        UpdateButtons();
    }

    /// <summary>
    /// Раскладка интерфейса под текущий клиентский размер окна.
    /// Сцена и статус занимают всё оставшееся место слева, правая панель — до 560 px
    /// (чтобы «Канистра топлива | 52 кр | 14 шт | дёшево» и подсказки помещались целиком).
    /// </summary>
    private void LayoutUi()
    {
        int cw = ClientSize.Width;
        int ch = ClientSize.Height;

        int rightW = Math.Min(RightPanelWidth, Math.Max(330, cw - Pad * 3 - 320));
        int rightX = cw - Pad - rightW;
        int leftW = Math.Max(320, rightX - Pad - Pad);

        // --- Сцена ---
        int statusTop = ch - Pad - StatusHeight;
        int sceneH = Math.Max(200, statusTop - Pad - _scene.Top);
        _scene.SetBounds(Pad, Pad, leftW, sceneH);

        // --- Статус ---
        _txtStatus.SetBounds(Pad, statusTop, leftW, StatusHeight);

        // --- Правая панель: рынок / трюм / планеты / кнопки ---
        const int labelH = 18;
        int btnH = 30, btnGap = 5;
        int gridH = btnH * 2 + btnGap;                  // 2 ряда кнопок
        int gridTop = ch - Pad - gridH;

        int listsTop = Pad;
        int listsAvail = Math.Max(120, gridTop - 8 - listsTop);
        int listContent = Math.Max(60, listsAvail - 3 * labelH);
        int hMarket = listContent * 45 / 100;
        int hCargo = listContent * 27 / 100;
        int hPlanets = listContent - hMarket - hCargo;

        int y = listsTop;
        _lblMarket.SetBounds(rightX, y, rightW, labelH);
        y += labelH;
        _lstMarket.SetBounds(rightX, y, rightW, hMarket);
        y += hMarket;

        _lblCargo.SetBounds(rightX, y, rightW, labelH);
        y += labelH;
        _lstCargo.SetBounds(rightX, y, rightW, hCargo);
        y += hCargo;

        _lblPlanets.SetBounds(rightX, y, rightW, labelH);
        y += labelH;
        _lstPlanets.SetBounds(rightX, y, rightW, hPlanets);

        // --- Сетка кнопок 3×2 ---
        // Строка 1: Купить | Продать | Лететь
        // Строка 2: Заправить | Ремонт | Использовать
        // «Новая игра» перенесена в меню паузы (Esc) вместе с «Сохранить», «Загрузить» и «Рекорды».
        int bw = (rightW - btnGap * 2) / 3;
        Button[] row1 = { _btnBuy, _btnSell, _btnFly };
        Button[] row2 = { _btnRefuel, _btnRepair, _btnUse };
        for (int col = 0; col < 3; col++)
        {
            row1[col].SetBounds(rightX + col * (bw + btnGap), gridTop, bw, btnH);
            row2[col].SetBounds(rightX + col * (bw + btnGap), gridTop + btnH + btnGap, bw, btnH);
        }

        LayoutPauseMenu();
    }

    /// <summary>Центрирует панель меню паузы поверх окна и раскладывает её кнопки.</summary>
    private void LayoutPauseMenu()
    {
        if (_pausePanel == null) return;

        int cw = ClientSize.Width;
        int ch = ClientSize.Height;

        int pw = Math.Min(420, Math.Max(300, cw - 40));
        int bw = pw - 40;
        int bh = 34, gap = 8;
        int y = 64;

        var labels = _pausePanel.Tag as object[];
        if (labels is { Length: 2 } && labels[0] is Label title && labels[1] is Label hint)
        {
            title.SetBounds(10, 10, pw - 22, 36);
            hint.SetBounds(10, 40, pw - 22, 18);
        }

        Button?[] buttons = { _btnPauseResume, _btnPauseSave, _btnPauseLoad, _btnPauseRecords, _btnPauseNewGame };
        foreach (var b in buttons)
        {
            if (b == null) continue;
            b.SetBounds(20, y, bw, bh);
            y += bh + gap;
        }
        int ph = y + 8;

        _pausePanel.SetBounds((cw - pw) / 2, (ch - ph) / 2, pw, ph);
    }

    private void MakeButton(Button b, string text, EventHandler handler)
    {
        b.Text = text;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Color.FromArgb(80, 120, 200);
        b.BackColor = Color.FromArgb(25, 35, 70);
        b.ForeColor = Color.FromArgb(220, 230, 255);
        b.Click += handler;
    }

    // =====================================================================
    //  Логика игры (вызовы модулей)
    // =====================================================================

    private void StartNewGame(bool prompt)
    {
        string name = "Капитан";
        if (prompt)
        {
            name = Prompt("Введите имя капитана:", "Капитан");
            if (string.IsNullOrWhiteSpace(name)) name = "Капитан";
        }
        _ship.Reset(name.Trim());

        // Секретные имена для демонстрации (без учёта регистра).
        string secretNote = "";
        string lowerName = _ship.CaptainName.ToLowerInvariant();
        if (lowerName == "test" || lowerName == "тест")
        {
            _ship.AddCargo("Пистолет", 1, 0);
            secretNote = " (секретное имя: выдан Пистолет)";
        }
        else if (lowerName == "boss")
        {
            _ship.Earn(5000);
            foreach (var sp in _market.Specials)
                _ship.AddCargo(sp.Name, 1, 0);
            secretNote = " (секретное имя: +5000 кр и все спецпредметы)";
        }

        _travel.CurrentPlanet = 0;
        _travel.BlockedTurns.Clear();
        _market.ClearModifiers();
        _pursuitTurns = 0;
        _agentArmed = false;
        _staySecondsLeft = 0;
        _pursuitAtDeparture = false;
        _stayTimer.Stop();
        _turns = 0;
        _gameOver = false;
        _pendingEvent = null;
        _flying = false;
        _scannedPlanet = -1;
        _scannedEvent = null;
        _txtStatus.Clear();
        if (_paused) SetPaused(false); // закрыть меню паузы и перезапустить таймер анимации
        OnArriveAtPlanet();
        RefreshAll();
        SetStatus($"Добро пожаловать, {_ship.CaptainName}! Вы на планете {_travel.Current.Name}.{secretNote}");
    }

    private void RefreshMarket()
    {
        _lstMarket.Items.Clear();
        int seed = _turns + 1;
        _marketItems = _market.GeneratePrices(_travel.CurrentPlanet, seed);
        foreach (var item in _marketItems)
        {
            if (item.IsSpecial)
            {
                var sp = _market.FindSpecial(item.Product.Name);
                string desc = sp?.Description ?? "";
                _lstMarket.Items.Add($"{item.Product.Name} | {item.Price} кр | {desc}");
            }
            else
            {
                string hint = _market.GetDemandHint(_travel.CurrentPlanet, item.Product.Name);
                _lstMarket.Items.Add($"{item.Product.Name} | {item.Price} кр | {item.Stock} шт | {hint}");
            }
        }
    }

    private void RefreshAll()
    {
        // Трюм: обычные товары и спецпредметы (с пометкой «[использовать]»)
        _lstCargo.Items.Clear();
        foreach (var c in _ship.Cargo)
        {
            bool special = _market.GetSpecialKind(c.Name) != SpecialKind.None;
            _lstCargo.Items.Add(special
                ? $"{c.Name} x{c.Qty} [использовать]"
                : $"{c.Name} x{c.Qty} (куп. {c.BuyPrice})");
        }
        if (_ship.Cargo.Count == 0) _lstCargo.Items.Add("(пусто)");

        // Планеты
        _lstPlanets.Items.Clear();
        for (int i = 0; i < _travel.Planets.Count; i++)
        {
            var p = _travel.Planets[i];
            string mark = i == _travel.CurrentPlanet ? "★ " : "  ";
            double cost = _travel.FuelCost(_travel.CurrentPlanet, i);
            int blocked = _travel.GetBlockedTurns(i);
            string extra = blocked > 0 ? $" | ЗАКРЫТА ещё {blocked} х." : "";
            _lstPlanets.Items.Add($"{mark}{p.Name} | топливо: {cost:0}{extra}");
        }

        UpdateButtons();
        _scene.Invalidate();
        UpdateTitle();
    }

    private void UpdateButtons()
    {
        bool busy = _flying || _gameOver || _paused;
        _btnBuy.Enabled = !busy;
        _btnSell.Enabled = !busy;
        _btnFly.Enabled = !busy;
        _btnRefuel.Enabled = !busy;
        _btnRepair.Enabled = !busy;
        _btnUse.Enabled = !busy;

        if (_btnPauseSave != null) _btnPauseSave.Enabled = !_flying;
        if (_btnPauseLoad != null) _btnPauseLoad.Enabled = !_flying;
        if (_btnPauseNewGame != null) _btnPauseNewGame.Enabled = !_flying;
    }

    /// <summary>Можно ли «Использовать» выбранный в трюме предмет: только спецпредметы.</summary>
    private bool IsSpecialCargoItem(int idx)
    {
        if (idx < 0 || idx >= _ship.Cargo.Count) return false;
        return _market.GetSpecialKind(_ship.Cargo[idx].Name) != SpecialKind.None;
    }

    private void UpdateTitle()
    {
        // Кредиты теперь показываются крупным блоком в HUD на сцене, поэтому в заголовке их нет.
        Text = $"Космический торговец — {_ship.CaptainName} | {_travel.Current.Name} | " +
               $"топливо: {_ship.Fuel:0}/{_ship.MaxFuel} | " +
               $"корпус: {_ship.Hull}/{_ship.MaxHull} | щит: {_ship.Shield}/{_ship.MaxShield} | " +
               $"трюм: {_ship.CargoUsed}/{_ship.CargoCapacity}";
    }

    /// <summary>
    /// Добавить сообщение в прокручиваемый статусный лог и прокрутить к последней строке.
    /// Лог ограничен по длине, чтобы не разрастался бесконечно.
    /// </summary>
    private void SetStatus(string text)
    {
        const int maxChars = 20000;
        if (_txtStatus.TextLength > 0)
            _txtStatus.AppendText(Environment.NewLine);
        _txtStatus.AppendText(text);
        if (_txtStatus.TextLength > maxChars)
        {
            int cut = _txtStatus.TextLength - maxChars;
            int nl = _txtStatus.Text.IndexOf('\n', cut);
            _txtStatus.Text = nl >= 0 && nl + 1 < _txtStatus.TextLength
                ? _txtStatus.Text[(nl + 1)..]
                : _txtStatus.Text[cut..];
        }
        _txtStatus.SelectionStart = _txtStatus.TextLength;
        _txtStatus.SelectionLength = 0;
        _txtStatus.ScrollToCaret();
    }

    // ---------- Кнопки рынка ----------

    private void Buy_Click(object? sender, EventArgs e)
    {
        int idx = _lstMarket.SelectedIndex;
        if (idx < 0 || idx >= _marketItems.Length) { SetStatus("Выберите товар в списке рынка."); return; }
        var item = _marketItems[idx];

        // Спецпредмет всегда берётся по 1 шт. (щит/бочка/сканер/улучшение/пистолет).
        if (item.IsSpecial)
        {
            if (_ship.Credits < item.Price) { SetStatus($"Не хватает кредитов: нужно {item.Price} кр, есть {_ship.Credits} кр."); return; }
            if (_ship.CargoFree < 1) { SetStatus("В трюме нет места (спецпредмет занимает 1 единицу трюма)."); return; }
            if (!_market.Buy(_ship, item, 1)) { SetStatus("Покупка невозможна: не хватает кредитов или места в трюме."); return; }
            SetStatus($"Куплено: {item.Product.Name} за {item.Price} кр. Выберите его в трюме и нажмите «Использовать».");
            if (TryTriggerUndercoverAgent()) return;
            RefreshMarket();
            RefreshAll();
            return;
        }

        int qty = PromptInt($"Сколько купить «{item.Product.Name}» по {item.Price} кр?", 1);
        if (qty <= 0) return;

        if (_market.Buy(_ship, item, qty))
        {
            SetStatus($"Куплено: {item.Product.Name} x{qty} за {item.Price * qty} кр.");
            if (TryTriggerUndercoverAgent()) return;
            RefreshMarket();
            RefreshAll();
        }
        else SetStatus("Покупка невозможна: не хватает кредитов, места в трюме или товара.");
    }

    /// <summary>
    /// Во время розыска торговец на планете с шансом 5% — агент космополиции под прикрытием.
    /// После первой торговой операции (покупки или продажи) агент раскрывается: урон 20,
    /// планета блокируется на оставшиеся ходы погони (_pursuitTurns), игрока выгоняют с планеты.
    /// Возвращает true, если агент сработал.
    /// </summary>
    private bool TryTriggerUndercoverAgent()
    {
        if (!_agentArmed) return false;
        _agentArmed = false;

        int planet = _travel.CurrentPlanet;
        // Планета закрыта ровно на оставшиеся ходы розыска: когда погоня закончится (_pursuitTurns == 0),
        // блокировка истечёт и планета снова откроется автоматически.
        if (_pursuitTurns > 0) _travel.BlockPlanet(planet, _pursuitTurns);
        int dmg = _ship.Damage(20);

        int target = _travel.FindNearestAvailable(planet);
        string banish;
        if (target >= 0)
        {
            _travel.ForceFly(_ship, target);
            banish = $"Вас выдворили с планеты {_travel.Planets[planet].Name} — вы на {_travel.Planets[target].Name}. " +
                     (_pursuitTurns > 0 ? $"Планета {_travel.Planets[planet].Name} закрыта ещё на {_pursuitTurns} ход(ов) розыска." : "");
        }
        else
        {
            banish = $"Вас выгнали из магазина на {_travel.Planets[planet].Name}.";
        }

        _stayTimer.Stop();
        _staySecondsLeft = 0;
        _agentArmed = false;

        string msg = $"АГЕНТ КОСМОПОЛИЦИИ ПОД ПРИКРЫТИЕМ РАСКРЫТ! «Торговец» выхватил оружие и открыл огонь: " +
                     $"прочность -{dmg} (корпус {_ship.Hull}/{_ship.MaxHull}). {banish}";
        SetStatus(msg);
        MessageBox.Show(this, msg, "Агент под прикрытием", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        if (_ship.IsDestroyed) { HandleShipDestroyed("агент космополиции"); return true; }

        OnArriveAtPlanet();
        RefreshAll();
        return true;
    }

    private void Sell_Click(object? sender, EventArgs e)
    {
        int idx = _lstMarket.SelectedIndex;
        if (idx < 0 || idx >= _marketItems.Length) { SetStatus("Выберите товар в списке рынка."); return; }
        var item = _marketItems[idx];
        int have = _ship.GetQty(item.Product.Name);
        if (have <= 0) { SetStatus($"В трюме нет «{item.Product.Name}»."); return; }

        int qty = PromptInt($"Сколько продать «{item.Product.Name}»? (в трюме {have})", 1);
        if (qty <= 0) return;

        int sellPrice = _market.GetSellPrice(item, _travel.CurrentPlanet);
        if (_market.Sell(_ship, item, qty, _travel.CurrentPlanet))
        {
            SetStatus($"Продано: {item.Product.Name} x{qty} за {sellPrice * qty} кр.");
            if (TryTriggerUndercoverAgent()) return;
            RefreshMarket();
            RefreshAll();
        }
        else SetStatus("Продажа невозможна: в трюме недостаточно товара.");
    }

    private void Refuel_Click(object? sender, EventArgs e)
    {
        int cost = 2; // кредитов за 1 единицу топлива
        int need = (int)Math.Ceiling(_ship.MaxFuel - _ship.Fuel);
        if (need <= 0) { SetStatus("Бак уже полон."); return; }

        int available = Math.Min(need, _ship.Credits / cost);
        if (available <= 0) { SetStatus("Не хватает кредитов на топливо."); return; }

        int qty = PromptInt($"Сколько топлива залить? (есть {_ship.Credits} кр, цена {cost} кр/ед, можно до {available})", available);
        if (qty <= 0) return;
        qty = Math.Min(qty, available);

        _ship.Spend(qty * cost);
        _ship.Refuel(qty);
        SetStatus($"Заправлено {qty} ед. топлива за {qty * cost} кр.");
        RefreshAll();
    }

    private void Repair_Click(object? sender, EventArgs e)
    {
        int cost = 4; // кредитов за 1 единицу прочности
        int need = _ship.MaxHull - _ship.Hull;
        if (need <= 0) { SetStatus("Корпус в порядке."); return; }

        int available = Math.Min(need, _ship.Credits / cost);
        if (available <= 0) { SetStatus("Не хватает кредитов на ремонт."); return; }

        int qty = PromptInt($"Сколько прочности отремонтировать? (есть {_ship.Credits} кр, цена {cost} кр/ед, можно до {available})", available);
        if (qty <= 0) return;
        qty = Math.Min(qty, available);

        _ship.Spend(qty * cost);
        _ship.Repair(qty);
        SetStatus($"Отремонтировано {qty} ед. прочности за {qty * cost} кр. Щит ремонтом не восстанавливается.");
        RefreshAll();
    }

    // ---------- «Использовать» спецпредмет ----------

    private void Use_Click(object? sender, EventArgs e)
    {
        if (_flying || _gameOver) return;

        int idx = _lstCargo.SelectedIndex;
        if (idx < 0) { SetStatus("Выберите спецпредмет в списке трюма."); return; }
        if (!IsSpecialCargoItem(idx)) { SetStatus("Выбранный предмет нельзя использовать — это обычный товар."); return; }

        var item = _ship.Cargo[idx];
        var kind = _market.GetSpecialKind(item.Name);

        switch (kind)
        {
            case SpecialKind.FuelBarrel:
                UseFuelBarrel(item.Name);
                break;
            case SpecialKind.EnergyShield:
                UseEnergyShield(item.Name);
                break;
            case SpecialKind.Scanner:
                UseScanner(item.Name);
                break;
            case SpecialKind.CargoUpgrade:
                UseCargoUpgrade(item.Name);
                break;
            case SpecialKind.Pistol:
                UsePistol(item.Name);
                break;
            default:
                SetStatus("Этот предмет нельзя использовать.");
                return;
        }

        // После эффекта — обновить списки (трюм/рынок) и кнопки.
        RefreshAll();
    }

    /// <summary>Бочка: 65% — +30 топлива, 35% — взрыв: -40 корпуса и -20 топлива.</summary>
    private void UseFuelBarrel(string name)
    {
        // Предмет расходуется в любом случае.
        _ship.RemoveCargo(name, 1);

        if (Random.Shared.NextDouble() < 0.65)
        {
            double before = _ship.Fuel;
            _ship.Refuel(30);
            SetStatus($"Бочка с топливом: +30 топлива (было {before:0}, стало {_ship.Fuel:0}/{_ship.MaxFuel}).");
        }
        else
        {
            int shieldBefore = _ship.Shield;
            int toHull = _ship.Damage(40);
            _ship.SpendFuel(20);
            string shieldNote = shieldBefore > 0 ? $" (щит поглотил {shieldBefore - _ship.Shield} урона)" : "";
            SetStatus($"Бочка ВЗОРВАЛАСЬ! Корпус -{toHull}{shieldNote}, топливо -20.");

            if (_ship.IsDestroyed) HandleShipDestroyed("Взрыв бочки");
        }
    }

    /// <summary>Щит: +50 очков щита поверх корпуса (не накапливается сверх MaxShield).</summary>
    private void UseEnergyShield(string name)
    {
        if (_ship.Shield >= _ship.MaxShield)
        {
            SetStatus($"Щит уже полон ({_ship.Shield}/{_ship.MaxShield}) — предмет не потрачен.");
            return;
        }

        _ship.RemoveCargo(name, 1);
        int added = _ship.AddShield(50);
        SetStatus($"Установлен энергетический щит: +{added} (щит {_ship.Shield}/{_ship.MaxShield}).");
    }

    /// <summary>Улучшение хранилища: навсегда +5 к вместимости трюма (до 50).</summary>
    private void UseCargoUpgrade(string name)
    {
        if (_ship.CargoCapacity >= Ship.MaxCargoCapacity)
        {
            SetStatus($"Вместимость трюма уже максимальна ({_ship.CargoCapacity}/{Ship.MaxCargoCapacity}) — предмет не потрачен.");
            return;
        }

        _ship.RemoveCargo(name, 1);
        int before = _ship.CargoCapacity;
        _ship.UpgradeCargo(Market.CargoUpgradeAmount);
        SetStatus($"Хранилище улучшено: вместимость трюма {before} -> {_ship.CargoCapacity} (максимум {Ship.MaxCargoCapacity}).");
    }

    // ---------- Пистолет: запугивание торговца ----------

    private sealed class PistolChoice
    {
        public bool ReduceBuy { get; init; } = true;
        public string? Product { get; init; }      // null — все товары планеты
        public int Percent { get; init; } = 10;
    }

    /// <summary>
    /// Пистолет: диалог запугивания (режим, товар/все товары, процент) с показом шанса успеха.
    /// Успех — цены меняются; провал — 50/50 блокировка планеты на 8 ходов или перестрелка (40% смерть / 60% погоня).
    /// </summary>
    private void UsePistol(string name)
    {
        if (_travel.IsBlocked(_travel.CurrentPlanet))
        {
            SetStatus("Планета закрыта для торговли — запугивать некого.");
            return;
        }

        var choice = ShowPistolDialog();
        if (choice == null) { SetStatus("Пистолет не использован."); return; }

        // Пистолет многоразовый: из трюма не удаляется ни при успехе, ни при провале.

        int planet = _travel.CurrentPlanet;
        int chance = Market.PistolSuccessChance(choice.Percent);

        if (Random.Shared.Next(100) < chance)
        {
            _market.ApplyPriceChange(planet, choice.Product, choice.ReduceBuy, choice.Percent);
            string what = choice.Product == null ? "все товары планеты" : $"«{choice.Product}»";
            string effect = choice.ReduceBuy
                ? $"цены покупки на {what} снижены на {choice.Percent}%"
                : $"цены продажи на {what} подняты на {choice.Percent}%";
            string okMsg = $"УСПЕХ! Торговец на {_travel.Current.Name} испуган: {effect}.";
            SetStatus(okMsg);
            MessageBox.Show(this, okMsg, "Запугивание удалось", MessageBoxButtons.OK, MessageBoxIcon.Information);
            RefreshMarket();
            RefreshAll();
            return;
        }

        // ---------- Провал ----------
        if (Random.Shared.Next(2) == 0)
        {
            // Вариант А (50%) — блокировка планеты на 8 ходов и выдворение на соседнюю.
            _travel.BlockPlanet(planet, Market.AlarmBlockTurns);
            int target = _travel.FindNearestAvailable(planet);
            string where;
            if (target >= 0)
            {
                _travel.ForceFly(_ship, target);
                where = $"Вы выдворены на соседнюю планету {_travel.Planets[target].Name}.";
            }
            else
            {
                where = "Доступных планет для перелёта нет.";
            }
            string failMsg =
                $"ПРОВАЛ! Торговец на {_travel.Planets[planet].Name} не испугался и поднял тревогу. " +
                $"Планета {_travel.Planets[planet].Name} закрыта для перелётов и торговли на {Market.AlarmBlockTurns} ходов. {where}";
            SetStatus(failMsg);
            MessageBox.Show(this, failMsg, "Запугивание провалилось", MessageBoxButtons.OK, MessageBoxIcon.Warning);

            OnArriveAtPlanet();
            RefreshAll();
            return;
        }

        // Вариант Б (50%) — перестрелка с торговцем: 40% гибель / 60% выживание и погоня.
        if (Random.Shared.NextDouble() < Market.ShootoutDeathChance)
        {
            string deadMsg =
                $"ПЕРЕСТРЕЛКА! Торговец выхватил оружие и выстрелил первым. Вы убиты на планете {_travel.Planets[planet].Name}. " +
                "Игра окончена — результат записан в рекорды.";
            SetStatus(deadMsg);
            MessageBox.Show(this, deadMsg, "Вы погибли", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _ship.Damage(_ship.Hull + _ship.Shield + 1000); // мгновенная гибель
            HandleShipDestroyed("перестрелка с торговцем");
            RefreshAll();
            return;
        }

        // Выживание: планета закрыта на 20 ходов, погоня космополиции на 15 ходов.
        _travel.BlockPlanet(planet, Market.ShootoutBlockTurns);
        _pursuitTurns = Market.PursuitTurns;
        int dest = _travel.FindNearestAvailable(planet);
        string flight;
        if (dest >= 0)
        {
            _travel.ForceFly(_ship, dest);
            flight = $"Вы вырвались из перестрелки и ушли на планету {_travel.Planets[dest].Name}.";
        }
        else
        {
            flight = "Вы вырвались из перестрелки.";
        }
        string chaseMsg =
            $"ПЕРЕСТРЕЛКА! Торговец на {_travel.Planets[planet].Name} не убит, но и вас не достал — вы выжили. " +
            $"Планета {_travel.Planets[planet].Name} закрыта на {Market.ShootoutBlockTurns} ходов. {flight} " +
            $"За вами началась погоня космополиции на {Market.PursuitTurns} ходов: при перелётах возможен перехват, " +
            $"на планетах вас ждут агенты под прикрытием, а задерживаться дольше {Market.PursuitStaySeconds} секунд нельзя!";
        SetStatus(chaseMsg);
        MessageBox.Show(this, chaseMsg, "Перестрелка: вы выжили!", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        OnArriveAtPlanet();
        RefreshAll();
    }

    /// <summary>Диалог запугивания: режим, товар/все товары, процент и живой показ шанса успеха.</summary>
    private PistolChoice? ShowPistolDialog()
    {
        using var f = new Form
        {
            Text = "Пистолет — запугивание торговца",
            Width = 520, Height = 430,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false,
            BackColor = Color.FromArgb(18, 24, 50), ForeColor = Color.FromArgb(220, 230, 255),
            Font = new Font("Consolas", 10f)
        };

        var rbReduceBuy = new RadioButton { Text = "Уменьшить цену покупки", Checked = true, Location = new Point(20, 20), AutoSize = true };
        var rbRaiseSell = new RadioButton { Text = "Увеличить цену продажи", Location = new Point(20, 46), AutoSize = true };

        var lblTarget = new Label { Text = "Цель:", Location = new Point(20, 80), AutoSize = true };
        var cbTarget = new ComboBox { Location = new Point(100, 76), Width = 380, DropDownStyle = ComboBoxStyle.DropDownList };
        cbTarget.Items.Add("Все товары текущего рынка");
        foreach (var item in _marketItems.Where(m => !m.IsSpecial))
            cbTarget.Items.Add(item.Product.Name);
        cbTarget.SelectedIndex = 0;

        var lblPct = new Label { Text = "Изменение цены, %:", Location = new Point(20, 116), AutoSize = true };
        var numPct = new NumericUpDown
        {
            Location = new Point(230, 112), Width = 80, Minimum = 10, Maximum = 90, Value = 10, Increment = 5
        };
        var trackPct = new TrackBar
        {
            Location = new Point(320, 106), Width = 160, Minimum = 10, Maximum = 90, TickFrequency = 10, Value = 10, AutoSize = false, Height = 36
        };

        var lblChance = new Label
        {
            Location = new Point(20, 160), Size = new Size(470, 40),
            Font = new Font("Consolas", 11f, FontStyle.Bold), ForeColor = Color.Gold
        };
        var lblFormula = new Label
        {
            Location = new Point(20, 200), Size = new Size(470, 22),
            ForeColor = Color.FromArgb(150, 170, 210)
        };
        var lblFail = new Label
        {
            Location = new Point(20, 228), Size = new Size(470, 80),
            ForeColor = Color.FromArgb(255, 160, 140),
            Text = "При провале (50/50):\n• Тревога — планета закрыта на 8 ходов, вас выдворят на соседнюю;\n" +
                   "• Перестрелка — 40% гибель, 60% планета закрыта на 20 ходов\n   и погоня космополиции на 15 ходов."
        };

        var ok = new Button { Text = "Применить", DialogResult = DialogResult.OK, Location = new Point(280, 340), Width = 110 };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, Location = new Point(398, 340), Width = 80 };

        void UpdateChance()
        {
            int pct = (int)numPct.Value;
            int ch = Market.PistolSuccessChance(pct);
            lblChance.Text = $"Шанс успеха: {ch}%";
            lblFormula.Text = $"Формула: 95% - ({pct}% / 2) = {ch}% (мин. 5%, макс. 95%)";
        }
        numPct.ValueChanged += (_, _) => { trackPct.Value = (int)numPct.Value; UpdateChance(); };
        trackPct.ValueChanged += (_, _) => { numPct.Value = trackPct.Value; UpdateChance(); };
        UpdateChance();

        f.Controls.AddRange(new Control[] {
            rbReduceBuy, rbRaiseSell, lblTarget, cbTarget, lblPct, numPct, trackPct, lblChance, lblFormula, lblFail, ok, cancel
        });
        f.AcceptButton = ok;
        f.CancelButton = cancel;

        if (f.ShowDialog(this) != DialogResult.OK) return null;

        string? product = cbTarget.SelectedIndex <= 0 ? null : cbTarget.SelectedItem?.ToString();
        return new PistolChoice
        {
            ReduceBuy = rbReduceBuy.Checked,
            Product = product,
            Percent = (int)numPct.Value
        };
    }

    /// <summary>Сканер: выбор планеты -> цены на ней и заранее раскрытое событие на следующий перелёт туда.</summary>
    private void UseScanner(string name)
    {
        int cur = _travel.CurrentPlanet;
        var targets = new List<int>();
        for (int i = 0; i < _travel.Planets.Count; i++)
            if (i != cur) targets.Add(i);
        if (targets.Count == 0) { SetStatus("Сканер не видит других планет."); return; }

        int? chosen = PickPlanetDialog(targets);
        if (chosen == null) { SetStatus("Сканер выключен — предмет не потрачен."); return; }

        int target = chosen.Value;
        var planet = _travel.Planets[target];

        // Разыгрываем конкретное событие для этой планеты и запоминаем пару (планета, событие).
        var ev = _events.RollConcrete(target, _ship);
        _scannedPlanet = target;
        _scannedEvent = ev;

        // Цены на выбранной планете (тот же генератор, что и на рынке: seed = turns + 1).
        var prices = _market.GeneratePrices(target, _turns + 1);
        var lines = new List<string>();
        foreach (var mi in prices.Where(m => !m.IsSpecial))
        {
            string hint = _market.GetDemandHint(target, mi.Product.Name);
            lines.Add($"  {mi.Product.Name} | {mi.Price} кр | {mi.Stock} шт | {hint}");
        }

        _ship.RemoveCargo(name, 1);
        string eventLine = ev.Type == EventType.None
            ? "Тихий полёт — событий не будет."
            : $"{SpaceEvents.ShortName(ev)} — {ev.Description}";
        SetStatus($"СКАНЕР: планета {planet.Name}\n" +
                  $"Событие при перелёте: {eventLine}\n" +
                  $"Текущие цены на {planet.Name}:\n" + string.Join("\n", lines));
    }

    /// <summary>Диалог выбора планеты для сканера. Возвращает индекс или null (отмена).</summary>
    private int? PickPlanetDialog(List<int> targets)
    {
        using var f = new Form
        {
            Text = "Сканер: выберите планету", Width = 460, Height = 360,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false
        };
        var lb = new ListBox
        {
            Location = new Point(10, 10), Size = new Size(424, 250),
            BackColor = Color.FromArgb(18, 22, 45), ForeColor = Color.FromArgb(220, 230, 255),
            Font = new Font("Consolas", 10f)
        };
        foreach (var i in targets)
        {
            var p = _travel.Planets[i];
            lb.Items.Add($"{p.Name} | топливо: {_travel.FuelCost(_travel.CurrentPlanet, i):0} | {p.Description}");
        }
        lb.SelectedIndex = 0;

        var ok = new Button { Text = "Сканировать", DialogResult = DialogResult.OK, Location = new Point(240, 272), Width = 110 };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, Location = new Point(358, 272), Width = 76 };
        f.Controls.AddRange(new Control[] { lb, ok, cancel });
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        f.Shown += (_, _) => lb.Focus();

        if (f.ShowDialog(this) != DialogResult.OK || lb.SelectedIndex < 0) return null;
        return targets[lb.SelectedIndex];
    }

    /// <summary>Обработка гибели корабля (общая для полёта и взрыва бочки).</summary>
    private void HandleShipDestroyed(string cause)
    {
        if (_gameOver) return;
        _gameOver = true;
        _stayTimer.Stop();
        _staySecondsLeft = 0;
        _pursuitTurns = 0;
        _agentArmed = false;
        _storage.AddRecord(new HighScore
        {
            CaptainName = _ship.CaptainName, Credits = _ship.Credits,
            Turns = _turns, Date = DateTime.Now
        });
        SetStatus($"КОРАБЛЬ УНИЧТОЖЕН ({cause})! Вы продержались ходов: {_turns}. Рекорд записан. Нажмите Esc и выберите «Новая игра».");
        MessageBox.Show(this, "Корабль уничтожен! Нажмите Esc и выберите «Новая игра».", "Конец игры",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        UpdateButtons();
    }

    // ---------- Сохранение / загрузка / рекорды ----------

    private void Save_Click(object? sender, EventArgs e)
    {
        if (_storage.SaveGame(_ship, _travel.CurrentPlanet, _turns,
                _pursuitTurns, _travel.BlockedTurns,
                _market.SnapshotBuyModifiers(), _market.SnapshotSellModifiers()))
            SetStatus($"Игра сохранена в {_storage.SavePath}");
        else
            SetStatus("Не удалось сохранить игру.");
    }

    private void Load_Click(object? sender, EventArgs e)
    {
        var state = _storage.LoadGame();
        if (state == null) { SetStatus("Сохранение не найдено или повреждено."); return; }

        _ship.Reset(state.CaptainName);
        _ship.Credits = state.Credits;
        _ship.Fuel = state.Fuel;
        _ship.Hull = state.Hull;
        _ship.Shield = Math.Clamp(state.Shield, 0, _ship.MaxShield);
        _ship.CargoCapacity = Math.Clamp(state.CargoCapacity, 1, Ship.MaxCargoCapacity);
        _ship.Cargo.Clear();
        foreach (var c in state.Cargo) _ship.AddCargo(c.Name, c.Qty, c.BuyPrice);

        _travel.CurrentPlanet = Math.Clamp(state.CurrentPlanet, 0, _travel.Planets.Count - 1);
        _travel.BlockedTurns.Clear();
        foreach (var kv in state.BlockedTurns)
            if (kv.Value > 0) _travel.BlockedTurns[kv.Key] = kv.Value;
        _market.RestoreModifiers(state.BuyModifiers, state.SellModifiers);
        _pursuitTurns = Math.Max(0, state.PursuitTurns);
        _agentArmed = false;
        _staySecondsLeft = 0;
        _pursuitAtDeparture = false;
        _stayTimer.Stop();
        _turns = state.Turns;
        _gameOver = false;
        _pendingEvent = null;
        _flying = false;
        _scannedPlanet = -1;
        _scannedEvent = null;
        OnArriveAtPlanet();
        RefreshAll();
        SetStatus($"Загружено сохранение от {state.SavedAt:dd.MM.yyyy HH:mm}. Вы на {_travel.Current.Name}.");
    }

    private void Records_Click(object? sender, EventArgs e)
    {
        var recs = _storage.LoadRecords();
        if (recs.Count == 0) { SetStatus("Таблица рекордов пуста."); return; }
        var lines = recs.Select((r, i) =>
            $"{i + 1}. {r.CaptainName} — {r.Credits} кр, ходов: {r.Turns}, {r.Date:dd.MM.yyyy}");
        SetStatus("РЕКОРДЫ:\n" + string.Join("\n", lines));
    }

    private void NewGame_Click(object? sender, EventArgs e)
    {
        if (_gameOver || MessageBox.Show(this, "Начать новую игру? Прогресс не сохранён.",
                "Новая игра", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            StartNewGame(prompt: true);
    }

    // ---------- Полёт и события ----------

    private void Fly_Click(object? sender, EventArgs e)
    {
        if (_flying || _gameOver) return;
        int idx = _lstPlanets.SelectedIndex;
        if (idx < 0) { SetStatus("Выберите планету в списке."); return; }
        if (idx == _travel.CurrentPlanet) { SetStatus("Вы уже здесь."); return; }

        if (!_travel.CanTravel(_ship, idx, out string reason)) { SetStatus(reason); return; }

        _flyFrom = _travel.CurrentPlanet;
        _flyTarget = idx;
        _flying = true;
        _flyProgress = 0;
        _pendingEvent = null;
        _pursuitAtDeparture = _pursuitTurns > 0;
        _stayTimer.Stop();
        UpdateButtons();
        SetStatus($"Полёт на {_travel.Planets[idx].Name}...");
    }

    private void AnimTimer_Tick(object? sender, EventArgs e)
    {
        _frame++;

        if (_flying)
        {
            _flyProgress++;
            if (_flyProgress >= 30)
            {
                FinishFlight();
            }
        }

        _scene.Invalidate();
    }

    private void FinishFlight()
    {
        _flying = false;
        var result = _travel.Fly(_ship, _flyTarget);
        if (!result.Success)
        {
            SetStatus(result.Message);
            UpdateButtons();
            return;
        }
        _turns++;
        // Прошёл ход: уменьшаем счётчики блокировок планет.
        _travel.TickBlocked();

        // Перехват космополиции в пути (во время розыска, шанс 35%, урон 15–30).
        SpaceEvent? intercept = null;
        if (_pursuitTurns > 0)
        {
            intercept = _events.RollPursuitIntercept(_ship);
            if (intercept != null) _events.Apply(intercept, _ship);
        }

        // Событие в полёте: если для этой планеты сканер заранее раскрыл событие — срабатывает именно оно.
        SpaceEvent ev;
        if (_scannedEvent != null && _scannedPlanet == _flyTarget)
        {
            ev = _scannedEvent;
            _scannedPlanet = -1;
            _scannedEvent = null;
        }
        else
        {
            ev = _events.Roll(_flyFrom, _flyTarget, _ship);
        }
        string evText = _events.Apply(ev, _ship);
        _pendingEvent = ev;

        // Рынок на новой планете (учитывает закрытые магазины, агентов и модификаторы цен).
        OnArriveAtPlanet();
        RefreshAll();

        if (ev.Type is EventType.Pirates or EventType.MeteorShower)
            _pendingEvent = ev; // покажем корабль/пирата на сцене на следующем кадре

        string interceptText = intercept != null ? $"\n{intercept.Title} {intercept.Description}" : "";

        // Прошёл ход розыска: погоня длится 15 ходов.
        if (_pursuitTurns > 0)
        {
            _pursuitTurns--;
            if (_pursuitTurns == 0)
            {
                _stayTimer.Stop();
                _staySecondsLeft = 0;
                _agentArmed = false;
                interceptText += "\nПогоня космополиции прекращена — вы оторвались!";
            }
        }

        if (_ship.IsDestroyed)
        {
            HandleShipDestroyed("атака в полёте");
            SetStatus($"{result.Message}{interceptText}\n{evText}\n\nКОРАБЛЬ УНИЧТОЖЕН! Вы продержались ходов: {_turns}. Рекорд записан.");
            return;
        }

        SetStatus($"{result.Message}{interceptText}\n{evText}");
    }

    /// <summary>
    /// Прилёт на планету (после перелёта, загрузки, новой игры, выдворения):
    /// сбрасывает таймер стоянки, бросает агента под прикрытием (5% во время розыска) и обновляет рынок.
    /// </summary>
    private void OnArriveAtPlanet()
    {
        _stayTimer.Stop();
        _agentArmed = false;
        _staySecondsLeft = 0;

        if (_pursuitTurns > 0)
        {
            // Торговец обычный (95%) или агент космополиции под прикрытием (5%).
            _agentArmed = _market.RollUndercoverAgent(Random.Shared);
            _staySecondsLeft = Market.PursuitStaySeconds;
            _stayTimer.Start();
        }

        RefreshMarket();
    }

    /// <summary>Обратный отсчёт 1 минуты на планете во время розыска.</summary>
    private void StayTimer_Tick(object? sender, EventArgs e)
    {
        if (_paused || _flying || _gameOver) return;
        if (_pursuitTurns <= 0 || _staySecondsLeft <= 0)
        {
            _stayTimer.Stop();
            return;
        }

        _staySecondsLeft--;
        if (_staySecondsLeft > 0) return;

        // Полиция настигла игрока: урон 25 и принудительный перелёт.
        _stayTimer.Stop();
        int planet = _travel.CurrentPlanet;
        int dmg = _ship.Damage(25);
        int dest = _travel.FindNearestAvailable(planet);
        string msg = $"ПОЛИЦИЯ НАСТИГЛА ВАС НА {_travel.Planets[planet].Name}! Патруль открыл огонь: прочность -{dmg} " +
                     $"(корпус {_ship.Hull}/{_ship.MaxHull}). ";
        if (dest >= 0)
        {
            _travel.ForceFly(_ship, dest);
            msg += $"Вас принудительно вынудили улететь на {_travel.Planets[dest].Name}.";
        }
        else
        {
            msg += "Улететь было некуда.";
        }
        // Принудительный перелёт тоже считается ходом.
        _turns++;
        _travel.TickBlocked();
        if (_pursuitTurns > 0)
        {
            _pursuitTurns--;
            if (_pursuitTurns == 0) msg += " Погоня космополиции прекращена.";
        }

        SetStatus(msg);
        MessageBox.Show(this, msg, "Космополиция", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        if (_ship.IsDestroyed)
        {
            HandleShipDestroyed("космополиция");
            return;
        }

        OnArriveAtPlanet();
        RefreshAll();
    }

    // ---------- Диалоги ----------

    private string Prompt(string text, string defaultValue)
    {
        using var f = new Form
        {
            Text = "Ввод", Width = 360, Height = 160, StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false
        };
        var lbl = new Label { Text = text, Location = new Point(10, 12), Size = new Size(330, 20) };
        var tb = new TextBox { Text = defaultValue, Location = new Point(10, 38), Width = 320 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(170, 75), Width = 80 };
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, Location = new Point(255, 75), Width = 75 };
        f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        return f.ShowDialog(this) == DialogResult.OK ? tb.Text : defaultValue;
    }

    private int PromptInt(string text, int defaultValue)
    {
        string s = Prompt(text, defaultValue.ToString());
        return int.TryParse(s, out int v) ? v : 0;
    }

    // =====================================================================
    //  Отрисовка (пиксель-арт)
    // =====================================================================

    private void Scene_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.None;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        int w = _scene.ClientSize.Width;
        int h = _scene.ClientSize.Height;
        if (w <= 0 || h <= 0) return;

        g.Clear(Color.FromArgb(6, 8, 22));
        DrawStars(g, w, h);

        if (_flying)
        {
            DrawFlight(g, w, h);
            DrawHud(g);
            return;
        }

        // Пропорциональное масштабирование сцены относительно базового размера 620×470.
        float s = Math.Min(w / 620f, h / 470f);
        s = Math.Max(0.5f, s);

        // Верхняя панель HUD (кредиты + шкалы) занимает верхнюю полосу сцены.
        int hudTopH = HudTopHeight(s);

        var planet = _travel.Current;
        if (_sprites.TryGetValue(planet.SpriteKey, out var pBmp))
        {
            int ps = (int)(240 * s);
            g.DrawImage(pBmp, (int)(40 * s), h - (int)(280 * s), ps, ps);
        }

        float textY = Math.Max(16 * s, hudTopH + 6 * s);
        using (var f = new Font("Consolas", 14f * s, FontStyle.Bold))
            g.DrawString(planet.Name, f, Brushes.White, 50 * s, textY);
        using (var f = new Font("Consolas", 9f * s))
            g.DrawString(planet.Description, f, Brushes.LightSteelBlue, 50 * s, textY + 28 * s);

        int shipX = (int)(330 * s);
        int shipY = h - (int)(190 * s) + (int)(Math.Sin(_frame * 0.1) * 4);
        DrawSprite(g, "ship", shipX, shipY, s);

        // Голубая полоска щита над кораблём (только если Shield > 0).
        DrawShieldBar(g, shipX, shipY, s);

        // Патрульный корабль космополиции (красно-синие мигалки) — во время розыска.
        if (_pursuitTurns > 0)
        {
            string policeKey = (_frame / 6) % 2 == 0 ? "police_0" : "police_1";
            int px = (int)(480 * s) + (int)(Math.Sin(_frame * 0.05) * 10);
            int py = h - (int)(250 * s) + (int)(Math.Cos(_frame * 0.07) * 6);
            DrawSprite(g, policeKey, px, py, s * 1.2f);
        }

        DrawMiniMap(g, w, s, hudTopH);
        DrawHud(g);
    }

    /// <summary>Высота верхней HUD-панели (кредиты + шкалы) в пикселях сцены при масштабе s.</summary>
    private static int HudTopHeight(float s)
    {
        int creditsH = (int)(44 * s);          // блок кредитов
        int labelsH = 18;                       // подписи шкал
        int barH = Math.Max(12, (int)(16 * s));
        return creditsH + labelsH + barH + 16;
    }

    /// <summary>Голубая полоска энергетического щита над кораблём.</summary>
    private void DrawShieldBar(Graphics g, int shipX, int shipY, float s)
    {
        if (_ship.Shield <= 0) return;

        if (_sprites.TryGetValue("ship", out var bmp))
        {
            int sw = (int)(bmp.Width * s);
            int barW = Math.Max(40, sw);
            int barH = Math.Max(6, (int)(8 * s));
            int bx = shipX;
            int by = Math.Max(0, shipY - barH - 6);

            float pct = (float)_ship.ShieldPercent;
            using var bg = new SolidBrush(Color.FromArgb(30, 50, 80));
            g.FillRectangle(bg, bx, by, barW, barH);
            using var fg = new SolidBrush(Color.FromArgb(90, 200, 255));
            g.FillRectangle(fg, bx, by, (int)(barW * Math.Clamp(pct, 0f, 1f)), barH);
            using var pen = new Pen(Color.FromArgb(170, 235, 255));
            g.DrawRectangle(pen, bx, by, barW, barH);
        }
    }

    private void DrawStars(Graphics g, int w, int h)
    {
        using var small = new SolidBrush(Color.FromArgb(120, 140, 200));
        for (int i = 0; i < 70; i++)
        {
            int x = (i * 97 + _frame / 3) % w;
            int y = (i * 53 + _frame / 7) % h;
            g.FillRectangle(small, x, y, 2, 2);
        }
        if (_sprites.TryGetValue("star", out var starBmp))
        {
            for (int i = 0; i < 6; i++)
            {
                int x = (i * 131 + 40) % (w - 20);
                int y = (i * 71 + 30) % 200;
                float scale = (_frame / 10 + i) % 2 == 0 ? 1f : 0.6f;
                g.DrawImage(starBmp, x, y, starBmp.Width * scale, starBmp.Height * scale);
            }
        }
    }

    private void DrawFlight(Graphics g, int w, int h)
    {
        float s = Math.Max(0.5f, Math.Min(w / 620f, h / 470f));
        float t = Math.Min(1f, _flyProgress / 30f);
        int x = (int)(40 * s + t * (w - 160 * s));
        int y = h / 2 - (int)(40 * s) + (int)(Math.Sin(_frame * 0.3) * 6);
        DrawSprite(g, "ship", x, y, s);

        if (_pendingEvent?.Type == EventType.Pirates)
            DrawSprite(g, "pirate", w - (int)(170 * s), h / 2 - (int)(20 * s), s);

        // Погоня космополиции во время перелёта.
        if (_pursuitAtDeparture || _pursuitTurns > 0)
        {
            string policeKey = (_frame / 6) % 2 == 0 ? "police_0" : "police_1";
            DrawSprite(g, policeKey, x - (int)(110 * s), y + (int)(60 * s), s * 1.1f);
        }

        using var f = new Font("Consolas", 12f * s, FontStyle.Bold);
        g.DrawString($"Полёт на {_travel.Planets[_flyTarget].Name}...", f, Brushes.White, 20 * s, 16 * s);
    }

    private void DrawMiniMap(Graphics g, int w, float s, int topOffset)
    {
        int mapW = (int)(210 * s), mapH = (int)(150 * s);
        int mapX = w - mapW - (int)(10 * s), mapY = topOffset + (int)(6 * s);
        using var bg = new SolidBrush(Color.FromArgb(160, 10, 14, 34));
        g.FillRectangle(bg, mapX, mapY, mapW, mapH);
        using var pen = new Pen(Color.FromArgb(70, 100, 180));
        g.DrawRectangle(pen, mapX, mapY, mapW, mapH);

        float sx = mapW / 800f, sy = mapH / 500f;
        int dot = Math.Max(6, (int)(10 * s));
        for (int i = 0; i < _travel.Planets.Count; i++)
        {
            var p = _travel.Planets[i];
            int px = mapX + (int)(p.X * sx);
            int py = mapY + (int)(p.Y * sy);
            Color c = i == _travel.CurrentPlanet ? Color.LimeGreen
                : i == _flyTarget ? Color.Gold : Color.FromArgb(120, 150, 220);
            using var dotBrush = new SolidBrush(c);
            g.FillEllipse(dotBrush, px - dot / 2, py - dot / 2, dot, dot);
        }
    }

    private void DrawHud(Graphics g)
    {
        int w = _scene.ClientSize.Width;
        int h = _scene.ClientSize.Height;
        if (w <= 0 || h <= 0) return;

        float s = Math.Max(0.5f, Math.Min(w / 620f, h / 470f));

        // ---------------- Верхняя панель на сцене (слева) ----------------
        // [ КРЕДИТЫ — крупный заметный блок ]  затем шкалы: Топливо | Корпус (ХП) | Щит | Трюм
        int margin = 12;
        int top = 12;

        // Блок кредитов
        int creditsW = Math.Max(150, (int)(190 * s));
        int creditsH = Math.Max(36, (int)(44 * s));
        using (var bgCredits = new SolidBrush(Color.FromArgb(190, 20, 28, 60)))
            g.FillRectangle(bgCredits, margin, top, creditsW, creditsH);
        using (var penCredits = new Pen(Color.FromArgb(110, 190, 255)))
            g.DrawRectangle(penCredits, margin, top, creditsW, creditsH);

        using (var fSmall = new Font("Consolas", 8.5f * s, FontStyle.Bold))
            g.DrawString("КРЕДИТЫ", fSmall, new SolidBrush(Color.FromArgb(130, 190, 255)),
                margin + 8, top + 3);
        using (var fBig = new Font("Consolas", Math.Max(12f, 22f * s), FontStyle.Bold))
            g.DrawString($"{_ship.Credits}", fBig, Brushes.Gold, margin + 8, top + creditsH / 2 - (int)(14 * s));
        using (var fUnit = new Font("Consolas", 10f * s, FontStyle.Bold))
            g.DrawString("кр", fUnit, new SolidBrush(Color.FromArgb(255, 220, 120)),
                margin + creditsW - 26, top + creditsH - 20);

        // Четыре шкалы справа от блока кредитов
        int barsLeft = margin + creditsW + 12;
        int barsAreaW = Math.Max(200, w - barsLeft - margin);
        int gap = Math.Max(8, w / 60);
        int barW = Math.Max(80, (barsAreaW - gap * 3) / 4);
        int labelH = 16;
        int barH = Math.Max(12, (int)(16 * s));
        int barY = top + labelH;

        int x1 = barsLeft;
        int x2 = x1 + barW + gap;
        int x3 = x2 + barW + gap;
        int x4 = x3 + barW + gap;

        DrawBar(g, x1, barY, barW, barH, (float)_ship.FuelPercent, Color.Orange);
        DrawBar(g, x2, barY, barW, barH, (float)_ship.HullPercent, Color.LightGreen);
        DrawBar(g, x3, barY, barW, barH, (float)_ship.ShieldPercent, Color.FromArgb(90, 200, 255));
        DrawBar(g, x4, barY, barW, barH, (float)_ship.CargoPercent, Color.SteelBlue);

        using var f = new Font("Consolas", 9f * s, FontStyle.Bold);
        g.DrawString("ТОПЛИВО", f, Brushes.White, x1, top);
        g.DrawString("КОРПУС (ХП)", f, Brushes.White, x2, top);
        g.DrawString("ЩИТ", f, Brushes.White, x3, top);
        g.DrawString("ТРЮМ", f, Brushes.White, x4, top);

        using var fVal = new Font("Consolas", 8.5f * s, FontStyle.Bold);
        g.DrawString($"{_ship.Fuel:0}/{_ship.MaxFuel}", fVal, Brushes.White, x1, barY + barH + 2);
        g.DrawString($"{_ship.Hull}/{_ship.MaxHull}", fVal, Brushes.White, x2, barY + barH + 2);
        g.DrawString($"{_ship.Shield}/{_ship.MaxShield}", fVal, Brushes.White, x3, barY + barH + 2);
        g.DrawString($"{_ship.CargoUsed}/{_ship.CargoCapacity}", fVal, Brushes.White, x4, barY + barH + 2);

        // ---------------- Розыск космополиции: таймер стоянки и оставшиеся ходы погони ----------------
        if (_pursuitTurns > 0)
        {
            int hudH = HudTopHeight(s);
            int bannerY = hudH + 4;
            int bannerH = Math.Max(24, (int)(28 * s));
            using var bg = new SolidBrush(Color.FromArgb(200, 60, 16, 20));
            g.FillRectangle(bg, margin, bannerY, Math.Min(w - margin * 2, (int)(360 * s)), bannerH);
            using var pen = new Pen(Color.FromArgb(255, 90, 80));
            g.DrawRectangle(pen, margin, bannerY, Math.Min(w - margin * 2, (int)(360 * s)), bannerH);

            using var fPursuit = new Font("Consolas", 9.5f * s, FontStyle.Bold);
            string stay = _staySecondsLeft > 0 ? $"{_staySecondsLeft / 60:00}:{_staySecondsLeft % 60:00}" : "--:--";
            g.DrawString($"РОЗЫСК: погоня ещё {_pursuitTurns} х. | УЛЕТЕТЬ ДО: {stay}",
                fPursuit, Brushes.White, margin + 8, bannerY + (bannerH - (int)(16 * s)) / 2);
        }
    }

    private void DrawBar(Graphics g, int x, int y, int w, int h, float pct, Color color)
    {
        pct = Math.Clamp(pct, 0f, 1f);
        using var bg = new SolidBrush(Color.FromArgb(40, 45, 70));
        g.FillRectangle(bg, x, y, w, h);
        using var fg = new SolidBrush(color);
        g.FillRectangle(fg, x, y, (int)(w * pct), h);
        using var pen = new Pen(Color.White);
        g.DrawRectangle(pen, x, y, w, h);
    }

    private void DrawSprite(Graphics g, string key, int x, int y, float scale = 1f)
    {
        if (_sprites.TryGetValue(key, out var bmp))
            g.DrawImage(bmp, x, y, (int)(bmp.Width * scale), (int)(bmp.Height * scale));
    }

    // ---------- Owner-draw списков (иконки товаров) ----------

    private void ListBox_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var lb = (ListBox)sender!;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var back = new SolidBrush(selected ? Color.FromArgb(60, 80, 140) : Color.FromArgb(18, 22, 45));
        e.Graphics.FillRectangle(back, e.Bounds);

        string text = lb.Items[e.Index]?.ToString() ?? "";
        float textLeft = e.Bounds.Left + 4;
        string? iconKey = null;
        if (lb == _lstMarket && e.Index < _marketItems.Length)
        {
            iconKey = _marketItems[e.Index].Product.Icon;
        }
        else if (lb == _lstCargo && e.Index < _ship.Cargo.Count)
        {
            // Для спецпредметов в трюме — их иконка.
            var sp = _market.FindSpecial(_ship.Cargo[e.Index].Name);
            iconKey = sp?.Icon;
        }

        if (!string.IsNullOrEmpty(iconKey) && _sprites.TryGetValue(iconKey, out var bmp))
            e.Graphics.DrawImage(bmp, e.Bounds.Left + 4, e.Bounds.Top + 1, 20, 20);
        if (!string.IsNullOrEmpty(iconKey))
            textLeft = e.Bounds.Left + 30;
        else if (lb == _lstMarket)
            textLeft = e.Bounds.Left + 30;

        using var f = new Font("Consolas", 9.5f);
        using var br = new SolidBrush(Color.FromArgb(220, 230, 255));
        // Текст рисуем в пределах строки с обрезкой по ширине списка (без вылезания за края).
        var textRect = new RectangleF(textLeft, e.Bounds.Top + 3,
            Math.Max(10, e.Bounds.Right - textLeft - 4), e.Bounds.Height - 3);
        using var sf = new StringFormat
        {
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        e.Graphics.DrawString(text, f, br, textRect, sf);
    }
}
