"""Создаёт velodrive.db из Excel-файлов import/ (нужен openpyxl). Запуск: python build_db.py <папка import>"""
import sqlite3, sys, os, datetime, shutil, openpyxl
R=sys.argv[1]; H=os.path.dirname(os.path.abspath(__file__)); DBF=os.path.join(H,'velodrive.db')
if os.path.exists(DBF): os.remove(DBF)
cl=lambda s:' '.join(str(s).split())
def rows(f): return [r for r in openpyxl.load_workbook(os.path.join(R,f)).active.iter_rows(values_only=True) if any(c is not None for c in r)]
def iso(v):  # серийный номер Excel -> ГГГГ-ММ-ДД; нечитаемая дата (30.02.2023) -> NULL
    return (datetime.date(1899,12,30)+datetime.timedelta(days=int(v))).isoformat() if isinstance(v,(int,float)) else None
con=sqlite3.connect(DBF); con.executescript(open(os.path.join(H,'schema.sql'),encoding='utf-8').read())
def ref(t,n):
    r=con.execute(f'SELECT id FROM {t} WHERE name=?',(n,)).fetchone()
    return r[0] if r else con.execute(f'INSERT INTO {t}(name) VALUES(?)',(n,)).lastrowid
for r in rows('user_import.xlsx')[1:]:
    con.execute('INSERT INTO app_user(role_id,fio,login,password) VALUES(?,?,?,?)',(ref('role',cl(r[0])),cl(r[1]),cl(r[2]),str(r[3]).strip()))
for r in rows('Пункты выдачи_import.xlsx'): con.execute('INSERT INTO pickup_point(address) VALUES(?)',(cl(r[0]),))
for r in rows('Tovar.xlsx')[1:]:
    ph=os.path.splitext(cl(r[10]).lower())[0]+'.png' if r[10] else ''
    con.execute('INSERT INTO product VALUES(?,?,?,?,?,?,?,?,?,?,?)',(cl(r[0]),cl(r[1]),cl(r[2]),float(r[3]),ref('supplier',cl(r[4])),ref('manufacturer',cl(r[5])),ref('category',cl(r[6])),int(r[7]),int(r[8]),cl(r[9] or ''),ph))
for r in rows('Заказ_import.xlsx')[1:]:
    uid=con.execute('SELECT id FROM app_user WHERE fio=?',(cl(r[5]),)).fetchone()[0]
    con.execute('INSERT INTO orders VALUES(?,?,?,?,?,?,?)',(int(r[0]),iso(r[2]),iso(r[3]),int(r[4]),uid,int(r[6]),ref('status',cl(r[7]))))
    t=[x.strip() for x in str(r[1]).split(',')]
    for i in range(0,len(t),2): con.execute('INSERT INTO order_item VALUES(?,?,?)',(int(r[0]),t[i],int(t[i+1])))
con.commit(); print('База создана:',DBF)
