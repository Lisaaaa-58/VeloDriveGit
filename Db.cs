using System.Globalization;
using Microsoft.Data.Sqlite;
namespace VeloDrive;

public record User(int Id, string Fio, string Role);
public record Product(string Article, string Name, string Unit, double Price, string Supplier, string Maker,
    string Category, int Discount, int Stock, string Description, string Photo)
{ public double Final => Math.Round(Price * (100 - Discount) / 100.0, 2); }
public record OrderRow(int Id, string Items, string? OrderDate, string? DeliveryDate, string Address, string Fio, int Code, string Status);
public class VEx : Exception { public VEx(string m) : base(m) { } }   // ошибка проверки данных

/// <summary>Весь SQL-слой приложения.</summary>
public static class Db
{
    static readonly SqliteConnection Con = Open();
    static SqliteTransaction? Tx;
    public static readonly Dictionary<string, string> Sorts = new()
    {
        ["Без сортировки"] = "p.article", ["Цена ↑"] = "p.price*(100-p.discount)/100.0 ASC", ["Цена ↓"] = "p.price*(100-p.discount)/100.0 DESC",
        ["Остаток ↑"] = "p.stock ASC", ["Остаток ↓"] = "p.stock DESC", ["Скидка ↑"] = "p.discount ASC", ["Скидка ↓"] = "p.discount DESC",
        ["Название А–Я"] = "p.name ASC", ["Название Я–А"] = "p.name DESC"
    };

    static SqliteConnection Open()
    {
        var c = new SqliteConnection("Data Source=" + Path.Combine(AppContext.BaseDirectory, "velodrive.db"));
        c.Open();
        using (var p = c.CreateCommand()) { p.CommandText = "PRAGMA foreign_keys=ON"; p.ExecuteNonQuery(); }
        c.CreateFunction("LOWER_U", (string? s) => s?.ToLower() ?? "");   // регистронезависимый поиск по кириллице
        return c;
    }
    static SqliteCommand Cmd(string sql, object?[] a)
    {
        var c = Con.CreateCommand(); c.Transaction = Tx; c.CommandText = sql;
        for (int i = 0; i < a.Length; i++) c.Parameters.AddWithValue("$" + i, a[i] ?? DBNull.Value);
        return c;
    }
    static List<T> Q<T>(string sql, Func<SqliteDataReader, T> map, params object?[] a)
    {
        using var c = Cmd(sql, a); using var r = c.ExecuteReader();
        var l = new List<T>(); while (r.Read()) l.Add(map(r)); return l;
    }
    static void X(string sql, params object?[] a) { using var c = Cmd(sql, a); c.ExecuteNonQuery(); }
    static bool Exists(string sql, params object?[] a) => Q(sql, r => 1, a).Count > 0;
    static void InTx(Action act)
    {
        Tx = Con.BeginTransaction();
        try { act(); Tx.Commit(); } catch { Tx.Rollback(); throw; } finally { Tx.Dispose(); Tx = null; }
    }
    static long Ref(string t, string n)
    {
        var l = Q($"SELECT id FROM {t} WHERE name=$0", r => r.GetInt64(0), n);
        if (l.Count > 0) return l[0];
        X($"INSERT INTO {t}(name) VALUES($0)", n);
        return Q("SELECT last_insert_rowid()", r => r.GetInt64(0))[0];
    }

    public static User? Login(string login, string pass) =>
        Q("SELECT u.id,u.fio,r.name FROM app_user u JOIN role r ON r.id=u.role_id WHERE u.login=$0 AND u.password=$1",
          r => new User(r.GetInt32(0), r.GetString(1), r.GetString(2)), login, pass).FirstOrDefault();

    public static List<string> Names(string t)
    {
        if (t is not ("supplier" or "manufacturer" or "category" or "status")) throw new ArgumentException(t);
        return Q($"SELECT name FROM {t} ORDER BY id", r => r.GetString(0));
    }
    public static List<string> Points() => Q("SELECT address FROM pickup_point ORDER BY id", r => r.GetString(0));
    public static List<string> Clients() => Q("SELECT fio FROM app_user ORDER BY id", r => r.GetString(0));

    public static List<Product> Products(string search = "", string supplier = "", string sort = "Без сортировки")
    {
        var sql = @"SELECT p.article,p.name,p.unit,p.price,s.name,m.name,c.name,p.discount,p.stock,p.description,p.photo
            FROM product p JOIN supplier s ON s.id=p.supplier_id JOIN manufacturer m ON m.id=p.manufacturer_id JOIN category c ON c.id=p.category_id
            WHERE LOWER_U(p.article||' '||p.name||' '||p.unit||' '||s.name||' '||m.name||' '||c.name||' '||p.description) LIKE $0";
        var args = new List<object?> { "%" + search.Trim().ToLower() + "%" };
        if (supplier != "") { sql += " AND s.name=$1"; args.Add(supplier); }
        sql += " ORDER BY " + (Sorts.TryGetValue(sort, out var o) ? o : "p.article");
        return Q(sql, r => new Product(r.GetString(0), r.GetString(1), r.GetString(2), r.GetDouble(3), r.GetString(4), r.GetString(5),
            r.GetString(6), r.GetInt32(7), r.GetInt32(8), r.GetString(9), r.GetString(10)), args.ToArray());
    }

    public static void SaveProduct(Dictionary<string, string> d, bool isNew)
    {
        if (!double.TryParse(d["price"].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var price) ||
            !int.TryParse(d["discount"], out var disc) || !int.TryParse(d["stock"], out var stock))
            throw new VEx("Цена, скидка и количество должны быть числами (скидка и количество — целые)");
        if (d["article"] == "" || d["name"] == "" || d["unit"] == "") throw new VEx("Заполните артикул, наименование и единицу измерения");
        if (price < 0) throw new VEx("Цена не может быть отрицательной");
        if (disc < 0 || disc > 100) throw new VEx("Скидка должна быть от 0 до 100");
        if (stock < 0) throw new VEx("Количество на складе не может быть отрицательным");
        if (d["supplier"] == "" || d["maker"] == "" || d["category"] == "") throw new VEx("Укажите поставщика, производителя и категорию");
        if (isNew && Exists("SELECT 1 FROM product WHERE article=$0", d["article"])) throw new VEx("Товар с таким артикулом уже существует");
        InTx(() =>
        {
            long s = Ref("supplier", d["supplier"]), m = Ref("manufacturer", d["maker"]), c = Ref("category", d["category"]);
            if (isNew) X("INSERT INTO product VALUES($0,$1,$2,$3,$4,$5,$6,$7,$8,$9,'')", d["article"], d["name"], d["unit"], price, s, m, c, disc, stock, d["description"]);
            else X("UPDATE product SET name=$1,unit=$2,price=$3,supplier_id=$4,manufacturer_id=$5,category_id=$6,discount=$7,stock=$8,description=$9 WHERE article=$0",
                   d["article"], d["name"], d["unit"], price, s, m, c, disc, stock, d["description"]);
        });
    }
    /// <summary>Если товар есть в заказах — SqliteException (код 19).</summary>
    public static void DeleteProduct(string article) => X("DELETE FROM product WHERE article=$0", article);

    public static string Fmt(string? iso) => iso == null ? "не указана" : DateTime.Parse(iso, CultureInfo.InvariantCulture).ToString("dd.MM.yyyy");
    static string ParseDate(string s, string what)
    {
        if (!DateTime.TryParseExact(s, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            throw new VEx($"{what}: введите существующую дату в формате ДД.ММ.ГГГГ");
        return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public static List<OrderRow> Orders() => Q(@"SELECT o.id,COALESCE(GROUP_CONCAT(oi.article||' × '||oi.qty,'; '),''),o.order_date,o.delivery_date,pp.address,u.fio,o.code,st.name
        FROM orders o JOIN pickup_point pp ON pp.id=o.pickup_point_id JOIN app_user u ON u.id=o.user_id JOIN status st ON st.id=o.status_id
        LEFT JOIN order_item oi ON oi.order_id=o.id GROUP BY o.id ORDER BY o.id",
        r => new OrderRow(r.GetInt32(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3),
            r.GetString(4), r.GetString(5), r.GetInt32(6), r.GetString(7)));
    public static string OrderItemsText(int id) =>
        string.Join(", ", Q("SELECT article,qty FROM order_item WHERE order_id=$0 ORDER BY rowid", r => r.GetString(0) + ", " + r.GetInt32(1), id));

    public static void SaveOrder(int? id, Dictionary<string, string> d)
    {
        var t = d["items"].Split(',').Select(x => x.Trim()).Where(x => x != "").ToList();
        if (t.Count == 0 || t.Count % 2 != 0) throw new VEx("Состав: пары «артикул, количество» через запятую");
        var items = new Dictionary<string, int>();
        for (int i = 0; i < t.Count; i += 2)
        {
            if (!Exists("SELECT 1 FROM product WHERE article=$0", t[i])) throw new VEx("Неизвестный артикул: " + t[i]);
            if (!int.TryParse(t[i + 1], out var q) || q < 1) throw new VEx("Количество должно быть целым числом больше 0");
            items[t[i]] = items.GetValueOrDefault(t[i]) + q;
        }
        var od = ParseDate(d["order_date"], "Дата заказа"); var dd = ParseDate(d["delivery_date"], "Дата доставки");
        if (string.CompareOrdinal(dd, od) < 0) throw new VEx("Дата доставки не может быть раньше даты заказа");
        if (!int.TryParse(d["code"], out var code) || code < 0) throw new VEx("Код для получения — целое неотрицательное число");
        var p = Q("SELECT id FROM pickup_point WHERE address=$0", r => r.GetInt64(0), d["point"]);
        var u = Q("SELECT id FROM app_user WHERE fio=$0", r => r.GetInt64(0), d["client"]);
        var s = Q("SELECT id FROM status WHERE name=$0", r => r.GetInt64(0), d["status"]);
        if (p.Count == 0 || u.Count == 0 || s.Count == 0) throw new VEx("Выберите пункт выдачи, клиента и статус");
        InTx(() =>
        {
            long oid;
            if (id == null)
            {
                X("INSERT INTO orders(order_date,delivery_date,pickup_point_id,user_id,code,status_id) VALUES($0,$1,$2,$3,$4,$5)", od, dd, p[0], u[0], code, s[0]);
                oid = Q("SELECT last_insert_rowid()", r => r.GetInt64(0))[0];
            }
            else
            {
                oid = id.Value;
                X("UPDATE orders SET order_date=$0,delivery_date=$1,pickup_point_id=$2,user_id=$3,code=$4,status_id=$5 WHERE id=$6", od, dd, p[0], u[0], code, s[0], oid);
                X("DELETE FROM order_item WHERE order_id=$0", oid);
            }
            foreach (var kv in items) X("INSERT INTO order_item VALUES($0,$1,$2)", oid, kv.Key, kv.Value);
        });
    }
    public static void DeleteOrder(int id) => X("DELETE FROM orders WHERE id=$0", id);
}
