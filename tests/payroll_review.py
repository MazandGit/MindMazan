"""Run from repository root with Python 3."""
import re
import sqlite3
import xml.etree.ElementTree as ET
from pathlib import Path
import runpy

context = runpy.run_path("tests/staff_grid.py")
db = context["db"]
root = context["root"]
view = root / "Views/PayrollWindow.xaml"
code = Path(str(view)+".cs").read_text(encoding="utf-8")
for node in ET.parse(view).iter():
    for event in ("Click", "Closing", "TextChanged"):
        if event in node.attrib:
            assert "void " + node.attrib[event] + "(" in code

source = (root / "Services/PayrollReview.cs").read_text(encoding="utf-8")
sql = dict(re.findall(r'const string (\w+) = @"([^"]+)";', source))
db.executescript(sql["Schema"])
db.executescript(sql["Schema"])
args = dict(period="2026-11-22", id=1, rev=0, code="001", name="آزمون", unit="سورتینگ",
            days=26, rate=100, ot=50, benefits=20, deduct=70, opening=-50, adv=300,
            paid=1000, actor=1, time="test", detail="test")
with db:
    for row in [args, dict(args, rev=1, paid=1500), dict(args, id=2), dict(args,period="2026-12-22")]:
        assert db.execute(sql["Append"],row).rowcount == 1
        db.execute(sql["Audit"],row)
    assert db.execute(sql["Append"],args).rowcount == 0
    assert db.execute(sql["Append"],dict(args,rev=1)).rowcount == 0
    db.execute("UPDATE StaffProfiles SET DailyRate=999 WHERE Id=1")
latest = db.execute(sql["Latest"],dict(args,id=0)).fetchall()
assert len(latest)==2
item = db.execute(sql["Latest"],args).fetchone()
assert (item[1],item[6],item[-1]) == (2,100,1500)
assert db.execute("SELECT COUNT(*) FROM PayrollReviewV1 WHERE Status='REVIEW'").fetchone()[0]==4
try:
    with db:
        db.execute(sql["Append"],dict(args,rev=2))
        db.execute(sql["Audit"],dict(args,actor=0))
    raise AssertionError("invalid actor")
except sqlite3.IntegrityError:
    pass
assert db.execute(sql["Latest"],args).fetchone()[1]==2
assert db.execute("PRAGMA integrity_check").fetchone()[0]=="ok"
print("PASS: payroll XAML events, schema replay, snapshots, period separation, latest revisions, stale edits and audit rollback")
