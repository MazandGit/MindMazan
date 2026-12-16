"""Run from repository root with Python 3. No customer data or WPF runtime required."""
from pathlib import Path
import re
import sqlite3
import xml.etree.ElementTree as ET

root = Path("src/Mazandasht.Desktop")
for view in ("MainWindow", "Views/StaffWindow"):
    path = root / (view + ".xaml")
    tree = ET.parse(path)
    code = Path(str(path) + ".cs").read_text(encoding="utf-8-sig")
    for node in tree.iter():
        for key in ("Click", "Loaded", "Closing", "KeyDown", "PreviewKeyDown"):
            if key in node.attrib:
                handler = node.attrib[key]
                assert re.search(r"\b" + handler + r"\s*\(", code) or any(
                    handler in f.read_text(encoding="utf-8-sig") for f in root.glob("MainWindow.*.cs")
                ), handler

src = (root / "Services/StaffStore.cs").read_text(encoding="utf-8")
sql = dict(re.findall(r'const string (\w+) = @"([^"]+)";', src))
db = sqlite3.connect(":memory:")
db.execute("PRAGMA foreign_keys=ON")
base = (root / "Services/Database.cs").read_text(encoding="utf-8-sig")
for table in ("AppSettings", "AppUsers", "AuditEvents"):
    db.executescript(re.search("CREATE TABLE IF NOT EXISTS " + table + r"\([^;]+;", base)[0])
db.execute("INSERT INTO AppUsers VALUES(1,'test','test','ADMIN',X'00',X'00',1,1,'test')")
db.executescript(sql["Schema"])
db.executescript(sql["Schema"])
row = dict(code="a", name="آزمایشی", unit="سورتینگ", job="", rate=500, active=1)
try:
    with db:
        db.execute(sql["Insert"], row)
        db.execute(sql["Audit"], dict(actor=1, action="STAFF_CREATE", entity="1", time="test", detail="rev=1"))
        db.execute(sql["Insert"], dict(row, code="A"))
    raise AssertionError("accepted duplicate")
except sqlite3.IntegrityError as e:
    assert "UNIQUE" in str(e)
for table in ("StaffProfiles", "AuditEvents"):
    assert db.execute("SELECT COUNT(*) FROM " + table).fetchone()[0] == 0
with db:
    db.executemany(sql["Insert"], (dict(row, code=str(i), active=i%2, rate=None if i%5==0 else 500) for i in range(100000)))
    args = dict(q="سورتینگ", active=1)
    assert db.execute("SELECT COUNT(*),COUNT(DailyRate),SUM(DailyRate)" + sql["Filter"],args).fetchone() == (50000,40000,20000000)
    assert db.execute("SELECT Id" + sql["Filter"] + " ORDER BY Id DESC LIMIT 200 OFFSET 49800", args).fetchall()[-1] == (2,)
    for expected in [1,0]:
        assert db.execute(sql["Update"], dict(row, id=1,rev=1)).rowcount == expected
    for rate in [-1, 0.5]:
        try:
            db.execute(sql["Insert"],dict(row,code="invalid",rate=rate))
            raise AssertionError("accepted invalid rate")
        except sqlite3.IntegrityError:
            pass
print("PASS: XAML event names, schema replay, duplicate rollback, audit, revision, rate constraints, 100000 synthetic SQLite rows")
