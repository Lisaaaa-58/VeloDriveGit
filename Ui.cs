namespace VeloDrive;

/// <summary>Общий стиль по руководству: Arial; фоны #FFFFFF, #6A5ACD; акцент #4B0082; скидка > 15% — #483D8B.</summary>
static class Ui
{
    public static readonly Color Bg = Color.White, Bg2 = ColorTranslator.FromHtml("#6A5ACD"),
        Acc = ColorTranslator.FromHtml("#4B0082"), Disc = ColorTranslator.FromHtml("#483D8B");
    public static readonly Font F = new("Arial", 10), FB = new("Arial", 11, FontStyle.Bold), FH = new("Arial", 16, FontStyle.Bold);
    static readonly Dictionary<string, Image> cache = new();
    static string R(params string[] p) => Path.Combine(new[] { AppContext.BaseDirectory, "resources" }.Concat(p).ToArray());
    public static Image Pic(params string[] p)
    {
        var f = R(p);
        if (!cache.TryGetValue(f, out var img)) { using var s = Image.FromFile(f); img = new Bitmap(s); cache[f] = img; }
        return img;
    }
    public static bool Has(params string[] p) => File.Exists(R(p));
    public static Icon AppIcon() => new Icon(R("icon.ico"));
    public static Button Btn(string text, bool primary, EventHandler click)
    {
        var b = new Button { Text = text, Font = F, AutoSize = true, Padding = new Padding(8, 3, 8, 3), FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Acc : Bg, ForeColor = primary ? Color.White : Acc, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = primary ? Acc : Bg2; b.Click += click; return b;
    }
    public static Panel Header(string title)
    {
        var h = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Bg2 };
        h.Controls.Add(new PictureBox { Image = Pic("logo_small.png"), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Bg, Size = new Size(78, 48), Location = new Point(10, 8) });
        h.Controls.Add(new Label { Text = title, Font = FH, ForeColor = Color.White, AutoSize = true, Location = new Point(100, 18) });
        return h;
    }
}

/// <summary>Универсальная диалоговая форма с полями ввода.</summary>
public class FieldForm : Form
{
    readonly Dictionary<string, Control> w = new();
    readonly Label err = new() { ForeColor = Color.FromArgb(176, 0, 32), AutoSize = false, Size = new Size(570, 26), Location = new Point(14, 0) };
    public FieldForm(string title, (string Key, string Label, string[]? Opts, bool Strict)[] fields, Dictionary<string, string> vals,
        Func<Dictionary<string, string>, string?> save, params string[] locked)
    {
        Text = title; Font = Ui.F; BackColor = Ui.Bg; Icon = Ui.AppIcon(); FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; StartPosition = FormStartPosition.CenterParent;
        int y = 56; ClientSize = new Size(600, y + fields.Length * 34 + 100);
        Controls.Add(new Label { Text = title, Font = Ui.FH, ForeColor = Ui.Acc, AutoSize = true, Location = new Point(14, 12) });
        foreach (var f in fields)
        {
            Controls.Add(new Label { Text = f.Label, AutoSize = false, Size = new Size(220, 24), TextAlign = ContentAlignment.MiddleRight, Location = new Point(8, y) });
            Control c;
            if (f.Opts == null) c = new TextBox();
            else
            {
                var cb = new ComboBox { DropDownStyle = f.Strict ? ComboBoxStyle.DropDownList : ComboBoxStyle.DropDown };
                cb.Items.AddRange(f.Opts); c = cb;
            }
            c.Location = new Point(236, y); c.Width = 340; c.Text = vals.GetValueOrDefault(f.Key, "");
            if (locked.Contains(f.Key)) c.Enabled = false;
            w[f.Key] = c; Controls.Add(c); y += 34;
        }
        err.Top = y; Controls.Add(err);
        var ok = Ui.Btn("Сохранить", true, (s, e) => Submit(save)); ok.Location = new Point(236, y + 34);
        var cancel = Ui.Btn("Отмена", false, (s, e) => { }); cancel.DialogResult = DialogResult.Cancel; cancel.Location = new Point(360, y + 34);
        Controls.Add(ok); Controls.Add(cancel); AcceptButton = ok; CancelButton = cancel;
    }
    void Submit(Func<Dictionary<string, string>, string?> save)
    {
        var msg = save(w.ToDictionary(k => k.Key, k => k.Value.Text.Trim()));
        if (msg != null) { err.Text = msg; return; }
        DialogResult = DialogResult.OK;
    }
}

public class LoginForm : Form
{
    readonly TextBox tbLogin = new() { Location = new Point(140, 276), Width = 280 };
    readonly TextBox tbPass = new() { Location = new Point(140, 332), Width = 280, UseSystemPasswordChar = true };
    readonly Label err = new() { ForeColor = Color.FromArgb(176, 0, 32), AutoSize = false, Size = new Size(280, 22), Location = new Point(140, 362) };
    public LoginForm()
    {
        Text = "Вход в систему — ВелосипедДрайв"; Icon = Ui.AppIcon(); Font = Ui.F; BackColor = Ui.Bg;
        ClientSize = new Size(560, 520); StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        Controls.Add(new PictureBox { Image = Ui.Pic("logo.png"), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(200, 117), Location = new Point(180, 84) });
        Controls.Add(new Label { Text = "Авторизация", Font = Ui.FH, ForeColor = Ui.Acc, AutoSize = true, Location = new Point(205, 214) });
        Controls.Add(new Label { Text = "Логин", AutoSize = true, Location = new Point(140, 256) });
        Controls.Add(new Label { Text = "Пароль", AutoSize = true, Location = new Point(140, 312) });
        Controls.Add(tbLogin); Controls.Add(tbPass); Controls.Add(err);
        var ok = Ui.Btn("Войти", true, (s, e) => DoLogin()); ok.AutoSize = false; ok.Size = new Size(280, 34); ok.Location = new Point(140, 394);
        var guest = Ui.Btn("Войти как гость", false, (s, e) => Open(null)); guest.AutoSize = false; guest.Size = new Size(280, 34); guest.Location = new Point(140, 438);
        Controls.Add(ok); Controls.Add(guest); Controls.Add(Ui.Header("Вход в систему")); AcceptButton = ok;
    }
    void DoLogin()
    {
        var u = Db.Login(tbLogin.Text.Trim(), tbPass.Text);
        if (u == null) { err.Text = "Неверный логин или пароль"; return; }
        Open(u);
    }
    void Open(User? u)
    {
        Hide();
        using (var m = new MainForm(u)) m.ShowDialog();
        tbLogin.Clear(); tbPass.Clear(); err.Text = ""; Show();
    }
}
