using Microsoft.Data.Sqlite;
namespace VeloDrive;

public class MainForm : Form
{
    const string Admin = "Администратор", Manager = "Менеджер";
    readonly User? user; readonly string role; readonly bool tools;
    readonly Panel pProducts = new() { Dock = DockStyle.Fill }, pOrders = new() { Dock = DockStyle.Fill };
    readonly FlowLayoutPanel list = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Ui.Bg };
    readonly TextBox tbSearch = new() { Width = 240 };
    readonly ComboBox cbSort = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    readonly ComboBox cbSup = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    readonly DataGridView grid = new();

    public MainForm(User? u)
    {
        user = u; role = u?.Role ?? "Гость"; tools = role is Admin or Manager;
        Font = Ui.F; BackColor = Ui.Bg; Icon = Ui.AppIcon(); Size = new Size(1120, 760); MinimumSize = new Size(880, 560); StartPosition = FormStartPosition.CenterScreen;
        BuildProducts(); BuildOrders();
        var h = Ui.Header("ВелосипедДрайв");
        var nav = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false, Padding = new Padding(0, 14, 8, 0) };
        nav.Controls.Add(Ui.Btn("Выйти", false, (s, e) => Close()));
        if (tools) nav.Controls.Add(Ui.Btn("Заказы", false, (s, e) => ShowView(false)));
        nav.Controls.Add(Ui.Btn("Товары", false, (s, e) => ShowView(true)));
        nav.Controls.Add(new Label { Text = user == null ? "Гость" : $"{user.Fio} ({user.Role})", ForeColor = Color.White, AutoSize = true, Margin = new Padding(8, 6, 8, 0) });
        h.Controls.Add(nav); Controls.Add(h);
        pProducts.BringToFront(); pOrders.BringToFront();
        ShowView(true);
    }
    void ShowView(bool products)
    {
        pProducts.Visible = products; pOrders.Visible = !products;
        Text = (products ? "Товары" : "Заказы") + " — ВелосипедДрайв";
        if (products) FillProducts(); else FillOrders();
    }

    // ---------------- товары ----------------
    void BuildProducts()
    {
        pProducts.Controls.Add(list);
        list.Resize += (s, e) => { foreach (var c in list.Controls.OfType<Panel>()) c.Width = CardWidth(); };
        if (tools)
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(8, 10, 8, 0) };
            bar.Controls.Add(new Label { Text = "Поиск:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            bar.Controls.Add(tbSearch);
            cbSort.Items.AddRange(Db.Sorts.Keys.ToArray<object>()); cbSort.SelectedIndex = 0;
            cbSup.Items.Add("Все поставщики"); cbSup.Items.AddRange(Db.Names("supplier").ToArray<object>()); cbSup.SelectedIndex = 0;
            bar.Controls.Add(cbSort); bar.Controls.Add(cbSup);
            tbSearch.TextChanged += (s, e) => FillProducts(); cbSort.SelectedIndexChanged += (s, e) => FillProducts(); cbSup.SelectedIndexChanged += (s, e) => FillProducts();
            if (role == Admin) bar.Controls.Add(Ui.Btn("Добавить товар", true, (s, e) => EditProduct(null)));
            pProducts.Controls.Add(bar);
        }
        list.BringToFront(); Controls.Add(pProducts);
    }
    int CardWidth() => Math.Max(400, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 14);
    void FillProducts()
    {
        list.SuspendLayout();
        foreach (var c in list.Controls.Cast<Control>().ToList()) { list.Controls.Remove(c); c.Dispose(); }
        var rows = tools ? Db.Products(tbSearch.Text, cbSup.SelectedIndex <= 0 ? "" : cbSup.Text, cbSort.Text) : Db.Products();
        foreach (var p in rows) list.Controls.Add(Card(p));
        if (rows.Count == 0) list.Controls.Add(new Label { Text = "Ничего не найдено", AutoSize = true, Margin = new Padding(20) });
        list.ResumeLayout();
    }
    Panel Card(Product p)
    {
        var hi = p.Discount > 15; var bg = hi ? Ui.Disc : Ui.Bg; var fg = hi ? Color.White : Color.Black;
        var card = new Panel { Height = 150, Width = CardWidth(), BackColor = bg, Margin = new Padding(6, 4, 6, 4), BorderStyle = BorderStyle.FixedSingle };
        var photo = p.Photo != "" && Ui.Has("photos", p.Photo) ? p.Photo : "placeholder.png";
        var info = new Label { Dock = DockStyle.Fill, ForeColor = fg, BackColor = bg, Padding = new Padding(8),
            Text = $"{p.Name}\nКатегория: {p.Category}\n{p.Description}\nПроизводитель: {p.Maker}   Поставщик: {p.Supplier}\nАртикул: {p.Article}   Ед. изм.: {p.Unit}   Количество на складе: {p.Stock}" };
        var price = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 140, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0, 34, 0, 0), BackColor = bg };
        if (p.Discount > 0) price.Controls.Add(new Label { Text = $"{p.Price:0} ₽", Font = new Font("Arial", 10, FontStyle.Strikeout), ForeColor = fg, AutoSize = true });
        price.Controls.Add(new Label { Text = $"{p.Final:0} ₽", Font = Ui.FB, ForeColor = fg, AutoSize = true });
        price.Controls.Add(new Label { Text = $"Скидка: {p.Discount}%", ForeColor = fg, AutoSize = true });
        card.Controls.Add(info); card.Controls.Add(price);
        if (role == Admin)
        {
            var act = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 110, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0, 40, 0, 0), BackColor = bg };
            act.Controls.Add(Ui.Btn("Изменить", false, (s, e) => EditProduct(p)));
            act.Controls.Add(Ui.Btn("Удалить", false, (s, e) => DeleteProduct(p.Article)));
            card.Controls.Add(act);
        }
        card.Controls.Add(new PictureBox { Dock = DockStyle.Left, Width = 170, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Ui.Bg, Image = Ui.Pic("photos", photo) });
        info.BringToFront();
        return card;
    }
    void EditProduct(Product? p)
    {
        var fields = new (string, string, string[]?, bool)[]
        {
            ("article", "Артикул", null, false), ("name", "Наименование", null, false), ("unit", "Единица измерения", null, false), ("price", "Цена, ₽", null, false),
            ("supplier", "Поставщик", Db.Names("supplier").ToArray(), false), ("maker", "Производитель", Db.Names("manufacturer").ToArray(), false),
            ("category", "Категория", Db.Names("category").ToArray(), false), ("discount", "Скидка, %", null, false),
            ("stock", "Количество на складе", null, false), ("description", "Описание", null, false)
        };
        var v = new Dictionary<string, string> { ["unit"] = "шт.", ["discount"] = "0", ["stock"] = "0" };
        if (p != null)
            v = new() { ["article"] = p.Article, ["name"] = p.Name, ["unit"] = p.Unit, ["price"] = p.Price.ToString("0.##"), ["supplier"] = p.Supplier, ["maker"] = p.Maker,
                ["category"] = p.Category, ["discount"] = p.Discount.ToString(), ["stock"] = p.Stock.ToString(), ["description"] = p.Description };
        using var f = new FieldForm(p == null ? "Добавление товара" : "Изменение товара", fields, v,
            d => { try { Db.SaveProduct(d, p == null); return null; } catch (VEx ex) { return ex.Message; } }, p != null ? new[] { "article" } : Array.Empty<string>());
        if (f.ShowDialog(this) == DialogResult.OK) FillProducts();
    }
    void DeleteProduct(string article)
    {
        if (MessageBox.Show("Удалить товар " + article + "?", "Удаление", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { Db.DeleteProduct(article); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19) { MessageBox.Show("Нельзя удалить товар: он присутствует в заказах.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        FillProducts();
    }

    // ---------------- заказы ----------------
    void BuildOrders()
    {
        grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.RowHeadersVisible = false; grid.BackgroundColor = Ui.Bg;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True; grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Ui.Bg2; grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White; grid.ColumnHeadersDefaultCellStyle.Font = Ui.FB;
        foreach (var (n, t, w) in new[] { ("id", "№", 40), ("items", "Состав (артикул × кол-во)", 200), ("od", "Дата заказа", 90), ("dd", "Дата доставки", 90),
                                          ("pp", "Пункт выдачи", 230), ("cl", "Клиент", 180), ("code", "Код", 50), ("st", "Статус", 80) })
        { var i = grid.Columns.Add(n, t); grid.Columns[i].FillWeight = w; }
        pOrders.Controls.Add(grid);
        if (role == Admin)
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(8, 8, 8, 0) };
            bar.Controls.Add(Ui.Btn("Добавить заказ", true, (s, e) => EditOrder(null)));
            bar.Controls.Add(Ui.Btn("Изменить", false, (s, e) => { if (SelectedOrder() is int id) EditOrder(id); }));
            bar.Controls.Add(Ui.Btn("Удалить", false, (s, e) => DeleteOrder()));
            pOrders.Controls.Add(bar);
        }
        grid.BringToFront(); Controls.Add(pOrders);
    }
    void FillOrders()
    {
        grid.Rows.Clear();
        foreach (var o in Db.Orders()) grid.Rows.Add(o.Id, o.Items, Db.Fmt(o.OrderDate), Db.Fmt(o.DeliveryDate), o.Address, o.Fio, o.Code, o.Status);
    }
    int? SelectedOrder()
    {
        if (grid.CurrentRow?.Cells[0].Value is int id) return id;
        MessageBox.Show("Выберите заказ в таблице", "Заказы"); return null;
    }
    void EditOrder(int? id)
    {
        var o = id == null ? null : Db.Orders().First(r => r.Id == id);
        var v = new Dictionary<string, string> { ["status"] = "Новый" };
        if (o != null)
            v = new() { ["items"] = Db.OrderItemsText(o.Id), ["order_date"] = o.OrderDate == null ? "" : Db.Fmt(o.OrderDate), ["delivery_date"] = o.DeliveryDate == null ? "" : Db.Fmt(o.DeliveryDate),
                ["point"] = o.Address, ["client"] = o.Fio, ["code"] = o.Code.ToString(), ["status"] = o.Status };
        var fields = new (string, string, string[]?, bool)[]
        {
            ("items", "Состав: артикул, кол-во, ...", null, false), ("order_date", "Дата заказа (ДД.ММ.ГГГГ)", null, false), ("delivery_date", "Дата доставки (ДД.ММ.ГГГГ)", null, false),
            ("point", "Пункт выдачи", Db.Points().ToArray(), true), ("client", "Клиент", Db.Clients().ToArray(), true),
            ("code", "Код для получения", null, false), ("status", "Статус", Db.Names("status").ToArray(), true)
        };
        using var f = new FieldForm(o == null ? "Добавление заказа" : $"Изменение заказа №{o.Id}", fields, v,
            d => { try { Db.SaveOrder(id, d); return null; } catch (VEx ex) { return ex.Message; } });
        if (f.ShowDialog(this) == DialogResult.OK) FillOrders();
    }
    void DeleteOrder()
    {
        if (SelectedOrder() is not int id) return;
        if (MessageBox.Show($"Удалить заказ №{id}?", "Удаление", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Db.DeleteOrder(id); FillOrders();
    }
}
