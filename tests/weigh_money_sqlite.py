import re
import sqlite3
import sys
from pathlib import Path

source = Path(sys.argv[1]).read_text(encoding="utf-8-sig")
schema = re.search(r'CREATE VIEW IF NOT EXISTS WeighMoneyRows.*?END;(?=\s*CREATE INDEX IF NOT EXISTS IX_Documents_Status_Date)', source, re.S).group()
db = sqlite3.connect(':memory:')
db.row_factory = sqlite3.Row
db.executescript("""
CREATE TABLE Documents(Id INTEGER PRIMARY KEY,DocumentNo TEXT,DocumentDate TEXT,
 DocumentType TEXT,Status TEXT,PartyId INTEGER,AmountRial INTEGER,Notes TEXT);
CREATE TABLE Parties(Id INTEGER PRIMARY KEY,Name TEXT);
INSERT INTO Parties VALUES(1,'مصطفی'),(2,'مشتری');
""")
db.executescript(schema)
db.executescript(schema)

def enter(kind, party, amount):
    return db.execute("INSERT INTO Documents(DocumentType,Status,PartyId,AmountRial) VALUES(?,'REVIEW',?,?)",
                      (kind, party, amount)).lastrowid

def approve(row):
    db.execute("UPDATE Documents SET Status='APPROVED' WHERE Id=? AND Status='REVIEW'", (row,))

def balance(party):
    return db.execute("SELECT * FROM WeighMoneyBalances WHERE PartyId IS ?", (party,)).fetchone()

def must_reject(action):
    try:
        action()
    except sqlite3.IntegrityError:
        return
    raise AssertionError('Expected validation failure')

tip = enter('WT_TIP', 1, 300000)
assert balance(1) is None
approve(tip)
approve(enter('WT_TIP', 1, 200000))
approve(enter('WT_PAY', 1, 200000))
assert balance(1)['TipCount'] == 2 and balance(1)['Payable'] == 300000
must_reject(lambda: approve(enter('WT_PAY', 2, 1)))
pending = enter('WT_PAY', 1, 300000)
approve(enter('WT_PAY', 1, 300000))
must_reject(lambda: approve(pending))
assert balance(1)['Payable'] == 0
approve(enter('WT_CASH', None, 100000))
approve(enter('WT_DUE', 2, 400000))
approve(enter('WT_COLLECT', 2, 150000))
assert balance(2)['Receivable'] == 250000
assert balance(None)['DirectIncome'] + balance(2)['BilledIncome'] == 500000
approve(enter('WT_COLLECT', 2, 250000))
assert balance(2)['Receivable'] == 0
must_reject(lambda: enter('WT_CASH', 1, 100))
must_reject(lambda: enter('WT_TIP', None, 100))
must_reject(lambda: enter('WT_PAY', 1, -1))
print('PASS: tips, income, review, partial/full settlements, overpayment, isolation and validation')
