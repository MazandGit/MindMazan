using System;
using System.Data.SQLite;
using System.IO;
using Mazandasht.Desktop.Services;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public sealed class PaymentAllocationInvariantTests
    {
        private string _folder;
        private string _databasePath;
        private int _userId;
        private int _partyId;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "MindMazan_PaymentAllocation_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _databasePath = Path.Combine(_folder, "test.sqlite");
            MigrationRunner.ApplyPending(_databasePath,
                version => BackupService.CreateMigrationBackup(_databasePath, version).FilePath);
            using (var c = Open())
            {
                _userId = InsertUser(c);
                _partyId = InsertParty(c, _userId, "P-TEST-1");
            }
        }

        [TearDown]
        public void TearDown()
        {
            try { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); } catch { }
        }

        [Test]
        public void PaymentCanBeAllocatedAcrossInvoicesAndInvoicesCanReceiveMultiplePayments()
        {
            using (var c = Open())
            {
                int invoiceA = InsertDocument(c, _userId, _partyId, "PURCHASE_INVOICE", 7000, "INV-A");
                int invoiceB = InsertDocument(c, _userId, _partyId, "PURCHASE_INVOICE", 6000, "INV-B");
                int paymentA = InsertPayment(c, _userId, _partyId, "PAYMENT", 10000, "PAY-A");
                int paymentB = InsertPayment(c, _userId, _partyId, "PAYMENT", 5000, "PAY-B");

                InsertAllocation(c, paymentA, invoiceA, 6000);
                InsertAllocation(c, paymentA, invoiceB, 4000);
                InsertAllocation(c, paymentB, invoiceA, 1000);

                Assert.That(ScalarLong(c, "SELECT SUM(AllocatedAmountRial) FROM InvoicePaymentAllocations WHERE PaymentTransactionId=" + paymentA), Is.EqualTo(10000));
                Assert.That(ScalarLong(c, "SELECT SUM(AllocatedAmountRial) FROM InvoicePaymentAllocations WHERE TargetDocumentId=" + invoiceA), Is.EqualTo(7000));
            }
        }

        [Test]
        public void AllocationTriggersRejectOverpaymentWrongPartyAndWrongDirection()
        {
            using (var c = Open())
            {
                int invoice = InsertDocument(c, _userId, _partyId, "PURCHASE_INVOICE", 5000, "INV-C");
                int payment = InsertPayment(c, _userId, _partyId, "PAYMENT", 4000, "PAY-C");
                Assert.Throws<SQLiteException>(() => InsertAllocation(c, payment, invoice, 4001));

                int otherParty = InsertParty(c, _userId, "P-TEST-2");
                int otherInvoice = InsertDocument(c, _userId, otherParty, "PURCHASE_INVOICE", 10000, "INV-D");
                Assert.Throws<SQLiteException>(() => InsertAllocation(c, payment, otherInvoice, 1000));

                int receipt = InsertPayment(c, _userId, _partyId, "RECEIPT", 1000, "REC-C");
                Assert.Throws<SQLiteException>(() => InsertAllocation(c, receipt, invoice, 500));
            }
        }

        [Test]
        public void ApprovedAllocationReversalRestoresAvailableInvoiceCapacity()
        {
            using (var c = Open())
            {
                int invoiceA = InsertDocument(c, _userId, _partyId, "PURCHASE_INVOICE", 7000, "INV-E");
                int paymentA = InsertPayment(c, _userId, _partyId, "PAYMENT", 7000, "PAY-D");
                int paymentB = InsertPayment(c, _userId, _partyId, "PAYMENT", 2000, "PAY-E");
                InsertAllocation(c, paymentA, invoiceA, 7000);
                int allocationId = Convert.ToInt32(ScalarLong(c, "SELECT Id FROM InvoicePaymentAllocations WHERE PaymentTransactionId=" + paymentA));
                using (var cmd = new SQLiteCommand(@"
INSERT INTO PaymentAllocationReversals
(AllocationId,ReversedAmountRial,Reason,CreatedAt,CreatedBy,ApprovedAt,ApprovedBy)
VALUES(@id,2000,'correction','2026-12-03T10:00:00',@user,'2026-12-03T10:00:00',@user)", c))
                {
                    cmd.Parameters.AddWithValue("@id", allocationId);
                    cmd.Parameters.AddWithValue("@user", _userId);
                    cmd.ExecuteNonQuery();
                }
                InsertAllocation(c, paymentB, invoiceA, 2000);
                Assert.That(ScalarLong(c, "SELECT SUM(AllocatedAmountRial) FROM InvoicePaymentAllocations WHERE TargetDocumentId=" + invoiceA), Is.EqualTo(9000));
            }
        }

        [Test]
        public void ReceiptSnapshotContentIsImmutableButPrintMetadataCanChange()
        {
            using (var c = Open())
            {
                int invoice = InsertDocument(c, _userId, _partyId, "PURCHASE_INVOICE", 12000, "INV-G");
                using (var cmd = new SQLiteCommand(@"
INSERT INTO SettlementReceiptSnapshots
(ReceiptNo,ReceiptType,SourceDocumentId,PartyId,SnapshotJson,SnapshotSha256,LegalTextVersion,Status,CreatedAt,CreatedBy)
VALUES('SET-TEST-0001','INVOICE_SETTLEMENT',@doc,@party,'{}','aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa','test-1','ISSUED','2026-12-03T10:00:00',@user)", c))
                {
                    cmd.Parameters.AddWithValue("@doc", invoice);
                    cmd.Parameters.AddWithValue("@party", _partyId);
                    cmd.Parameters.AddWithValue("@user", _userId);
                    cmd.ExecuteNonQuery();
                }
                Assert.Throws<SQLiteException>(() =>
                {
                    using (var cmd = new SQLiteCommand("UPDATE SettlementReceiptSnapshots SET SnapshotJson='{"x":1}' WHERE ReceiptNo='SET-TEST-0001'", c))
                        cmd.ExecuteNonQuery();
                });
                using (var cmd = new SQLiteCommand("UPDATE SettlementReceiptSnapshots SET PrintCount=PrintCount+1,LastPrintedAt='2026-12-03T10:10:00' WHERE ReceiptNo='SET-TEST-0001'", c))
                    Assert.That(cmd.ExecuteNonQuery(), Is.EqualTo(1));
            }
        }

        private SQLiteConnection Open()
        {
            var c = new SQLiteConnection("Data Source=" + _databasePath + ";Version=3;");
            c.Open();
            using (var cmd = new SQLiteCommand("PRAGMA foreign_keys=ON", c)) cmd.ExecuteNonQuery();
            return c;
        }

        private int InsertUser(SQLiteConnection c)
        {
            using (var cmd = new SQLiteCommand(@"
INSERT INTO AppUsers(Username,DisplayName,Role,PasswordSalt,PasswordHash,Iterations,IsActive,CreatedAt)
VALUES('payment-test','Payment Test','ADMIN',X'00',X'00',1000,1,'2026-12-03T10:00:00')", c))
                cmd.ExecuteNonQuery();
            return Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c).ExecuteScalar());
        }

        private int InsertParty(SQLiteConnection c, int userId, string code)
        {
            using (var cmd = new SQLiteCommand(@"
INSERT INTO Parties(Code,Name,IsActive,CreatedAt,CreatedBy)
VALUES(@code,'طرف حساب آزمایشی',1,'2026-12-03T10:00:00',@user)", c))
            {
                cmd.Parameters.AddWithValue("@code", code);
                cmd.Parameters.AddWithValue("@user", userId);
                cmd.ExecuteNonQuery();
            }
            return Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c).ExecuteScalar());
        }

        private int InsertDocument(SQLiteConnection c, int userId, int partyId, string type, long amount, string no)
        {
            using (var cmd = new SQLiteCommand(@"
INSERT INTO Documents(DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,@type,'2026-12-03T10:00:00','APPROVED',@party,@amount,'',@user,'2026-12-03T10:00:00',@key)", c))
            {
                cmd.Parameters.AddWithValue("@no", no);
                cmd.Parameters.AddWithValue("@type", type);
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@amount", amount);
                cmd.Parameters.AddWithValue("@user", userId);
                cmd.Parameters.AddWithValue("@key", Guid.NewGuid().ToString("N"));
                cmd.ExecuteNonQuery();
            }
            return Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c).ExecuteScalar());
        }

        private int InsertPayment(SQLiteConnection c, int userId, int partyId, string direction, long amount, string no)
        {
            int documentId = InsertDocument(c, userId, partyId,
                direction == "PAYMENT" ? "PAYMENT_CASH" : "RECEIPT_CASH", amount, no);
            using (var cmd = new SQLiteCommand(@"
INSERT INTO PaymentTransactions(DocumentId,PartyId,PaymentDirection,Method,AmountRial)
VALUES(@doc,@party,@direction,'CASH',@amount)", c))
            {
                cmd.Parameters.AddWithValue("@doc", documentId);
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@direction", direction);
                cmd.Parameters.AddWithValue("@amount", amount);
                cmd.ExecuteNonQuery();
            }
            return Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c).ExecuteScalar());
        }

        private static void InsertAllocation(SQLiteConnection c, int paymentId, int targetDocumentId, long amount)
        {
            using (var cmd = new SQLiteCommand(@"
INSERT INTO InvoicePaymentAllocations(PaymentTransactionId,TargetDocumentId,AllocatedAmountRial)
VALUES(@payment,@target,@amount)", c))
            {
                cmd.Parameters.AddWithValue("@payment", paymentId);
                cmd.Parameters.AddWithValue("@target", targetDocumentId);
                cmd.Parameters.AddWithValue("@amount", amount);
                cmd.ExecuteNonQuery();
            }
        }

        private static long ScalarLong(SQLiteConnection c, string sql)
        {
            return Convert.ToInt64(new SQLiteCommand(sql, c).ExecuteScalar());
        }
    }
}
