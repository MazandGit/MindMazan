using System;
using System.Data.SQLite;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    public sealed class ChequeCreateInput
    {
        public string ChequeNo { get; set; }
        public string BankCode { get; set; }
        public string Direction { get; set; }
        public int PartyId { get; set; }
        public long AmountRial { get; set; }
        public DateTime IssueDate { get; set; }
        public DateTime DueDate { get; set; }
        public int? BankAccountId { get; set; }
        public string Notes { get; set; }
    }

    public static class ChequeExpenseService
    {
        public static int CreateCheque(ChequeCreateInput input)
        {
            if(input==null) throw new ArgumentNullException(nameof(input));
            if(string.IsNullOrWhiteSpace(input.ChequeNo)||string.IsNullOrWhiteSpace(input.BankCode))
                throw new ArgumentException("شماره چک و کد بانک الزامی است.");
            if(input.Direction!="PAYABLE"&&input.Direction!="RECEIVABLE") throw new ArgumentException("جهت چک نامعتبر است.");
            if(input.PartyId<=0||input.AmountRial<=0||input.DueDate==DateTime.MinValue) throw new ArgumentException("طرف حساب، مبلغ و سررسید چک الزامی است.");
            if(input.IssueDate>DateTime.MinValue && input.DueDate.Date<input.IssueDate.Date) throw new ArgumentException("سررسید چک قبل از تاریخ صدور است.");
            using(var c=Database.Open())
            using(var tx=c.BeginTransaction())
            {
                string type="CHEQUE";
                int year=new PersianCalendar().GetYear(input.IssueDate==DateTime.MinValue?DateTime.Today:input.IssueDate);
                string docNo=NextDocumentNo(c,tx,type,year);
                int docId=InsertDocument(c,tx,docNo,type,input.IssueDate==DateTime.MinValue?DateTime.Today:input.IssueDate,input.PartyId,input.AmountRial,input.Notes);
                using(var cmd=new SQLiteCommand(@"INSERT INTO PaymentTransactions
(DocumentId,PartyId,PaymentDirection,Method,AmountRial,BankCode,ChequeNo,DueDate,InstrumentStatus,Description)
VALUES(@d,@p,@direction,'CHEQUE',@amount,@bank,@cheque,@due,'ISSUED',@notes)",c,tx))
                {
                    cmd.Parameters.AddWithValue("@d",docId);cmd.Parameters.AddWithValue("@p",input.PartyId);
                    cmd.Parameters.AddWithValue("@direction",input.Direction=="PAYABLE"?"PAYMENT":"RECEIPT");
                    cmd.Parameters.AddWithValue("@amount",input.AmountRial);cmd.Parameters.AddWithValue("@bank",input.BankCode.Trim());
                    cmd.Parameters.AddWithValue("@cheque",input.ChequeNo.Trim());cmd.Parameters.AddWithValue("@due",input.DueDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@notes",input.Notes??"");cmd.ExecuteNonQuery();
                }
                int paymentId=Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
                using(var cmd=new SQLiteCommand(@"INSERT INTO ChequeRegister
(ChequeNo,BankCode,Direction,PartyId,AmountRial,IssueDate,DueDate,InstrumentStatus,SourcePaymentId,BankAccountId,Notes)
VALUES(@no,@bank,@direction,@party,@amount,@issue,@due,'ISSUED',@payment,@account,@notes)",c,tx))
                {
                    cmd.Parameters.AddWithValue("@no",input.ChequeNo.Trim());cmd.Parameters.AddWithValue("@bank",input.BankCode.Trim());
                    cmd.Parameters.AddWithValue("@direction",input.Direction);cmd.Parameters.AddWithValue("@party",input.PartyId);
                    cmd.Parameters.AddWithValue("@amount",input.AmountRial);cmd.Parameters.AddWithValue("@issue",input.IssueDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@due",input.DueDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@payment",paymentId);cmd.Parameters.AddWithValue("@account",input.BankAccountId.HasValue?(object)input.BankAccountId.Value:DBNull.Value);
                    cmd.Parameters.AddWithValue("@notes",input.Notes??"");cmd.ExecuteNonQuery();
                }
                int chequeId=Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
                AddChequeEvent(c,tx,chequeId,"ISSUED",docId,input.Notes);
                Audit(c,tx,"CHEQUE_CREATE",chequeId,input.ChequeNo);
                tx.Commit();
                return chequeId;
            }
        }

        public static void RecordChequeEvent(int chequeId,string eventType,string referenceNo,string notes)
        {
            string[] allowed={"DELIVERED","DEPOSITED","CLEARED","BOUNCED","CANCELLED","CORRECTED"};
            if(chequeId<=0||Array.IndexOf(allowed,eventType)<0) throw new ArgumentException("رویداد چک نامعتبر است.");
            if(!Session.IsAdministrator&&Session.Role!="MANAGER") throw new UnauthorizedAccessException("ثبت رویداد قطعی چک فقط برای مدیر مجاز است.");
            using(var c=Database.Open())
            using(var tx=c.BeginTransaction())
            {
                string current;
                using(var cmd=new SQLiteCommand("SELECT InstrumentStatus FROM ChequeRegister WHERE Id=@id",c,tx))
                {cmd.Parameters.AddWithValue("@id",chequeId);current=Convert.ToString(cmd.ExecuteScalar());}
                if(string.IsNullOrWhiteSpace(current)) throw new InvalidOperationException("چک پیدا نشد.");
                ValidateTransition(current,eventType);
                int eventDoc=CreateChequeEventDocument(c,tx,chequeId,eventType,notes);
                AddChequeEvent(c,tx,chequeId,eventType,eventDoc,notes,referenceNo);
                using(var cmd=new SQLiteCommand("UPDATE ChequeRegister SET InstrumentStatus=@s WHERE Id=@id",c,tx))
                {cmd.Parameters.AddWithValue("@s",eventType);cmd.Parameters.AddWithValue("@id",chequeId);cmd.ExecuteNonQuery();}
                using(var cmd=new SQLiteCommand("UPDATE PaymentTransactions SET InstrumentStatus=@s,ReferenceNo=@r WHERE Id=(SELECT SourcePaymentId FROM ChequeRegister WHERE Id=@id)",c,tx))
                {cmd.Parameters.AddWithValue("@s",eventType);cmd.Parameters.AddWithValue("@r",referenceNo??"");cmd.Parameters.AddWithValue("@id",chequeId);cmd.ExecuteNonQuery();}
                Audit(c,tx,"CHEQUE_EVENT",chequeId,eventType+" "+(referenceNo??""));
                tx.Commit();
            }
        }

        private static void ValidateTransition(string current,string next)
        {
            if(current=="CLEARED"||current=="BOUNCED"||current=="CANCELLED")
                throw new InvalidOperationException("چک در وضعیت نهایی است؛ رویداد جدید بدون سند اصلاحی مجاز نیست.");
            if(next=="CLEARED"&&current!="DEPOSITED"&&current!="DELIVERED")
                throw new InvalidOperationException("پاس‌شدن چک فقط پس از تحویل یا واگذاری مجاز است.");
            if(next=="BOUNCED"&&current!="DEPOSITED"&&current!="DELIVERED")
                throw new InvalidOperationException("برگشت چک فقط پس از تحویل یا واگذاری مجاز است.");
        }

        public static int CreateExpense(int categoryId,int? payeePartyId,long amountRial,string paymentMethod,
            int? bankAccountId,string costCenter,string description)
        {
            string[] methods={"UNPAID","CASH","BANK_TRANSFER"};
            if(categoryId<=0||amountRial<=0||Array.IndexOf(methods,paymentMethod)<0) throw new ArgumentException("اطلاعات هزینه نامعتبر است.");
            if(string.IsNullOrWhiteSpace(costCenter)) throw new ArgumentException("مرکز هزینه برای ثبت هزینه الزامی است.");
            CostCenterService.ValidateActiveCode(costCenter);
            if(paymentMethod=="BANK_TRANSFER"&&!bankAccountId.HasValue) throw new ArgumentException("برای پرداخت بانکی حساب بانک انتخاب شود.");
            if(!payeePartyId.HasValue) throw new ArgumentException("طرف حساب هزینه الزامی است؛ برای هزینه‌های خرد یک حساب عمومی تعریف کنید.");
            if(paymentMethod=="DEDUCT_FROM_PROCEEDS") throw new InvalidOperationException("هزینه کسرشده از عایدی باید در فاکتور فروش ثبت شود، نه به‌عنوان هزینه جاری شرکت.");
            using(var c=Database.Open())
            using(var tx=c.BeginTransaction())
            {
                using(var cmd=new SQLiteCommand("SELECT COUNT(*) FROM ExpenseCategories WHERE Id=@id AND IsActive=1",c,tx))
                {cmd.Parameters.AddWithValue("@id",categoryId);if(Convert.ToInt32(cmd.ExecuteScalar(),CultureInfo.InvariantCulture)!=1)throw new InvalidOperationException("سرفصل هزینه فعال نیست.");}
                string expenseType=paymentMethod=="UNPAID"?"EXPENSE_UNPAID":(paymentMethod=="CASH"?"EXPENSE_CASH":"EXPENSE_BANK_TRANSFER");
                string no=NextDocumentNo(c,tx,expenseType,new PersianCalendar().GetYear(DateTime.Today));
                int docId=InsertDocument(c,tx,no,expenseType,DateTime.Now,payeePartyId,amountRial,description);
                int? paymentId=null;
                if(paymentMethod=="CASH"||paymentMethod=="BANK_TRANSFER")
                {
                    string bankCode=null;
                    if(bankAccountId.HasValue)
                    using(var bankCmd=new SQLiteCommand("SELECT b.Code FROM BankAccounts a JOIN Banks b ON b.Id=a.BankId WHERE a.Id=@id AND a.IsActive=1",c,tx))
                    {bankCmd.Parameters.AddWithValue("@id",bankAccountId.Value);bankCode=Convert.ToString(bankCmd.ExecuteScalar());if(string.IsNullOrWhiteSpace(bankCode))throw new InvalidOperationException("حساب بانکی فعال پیدا نشد.");}
                    string paymentDocType = paymentMethod == "CASH" ? "PAYMENT_CASH" : "PAYMENT_BANK_TRANSFER";
                    string paymentDocNo = NextDocumentNo(c,tx,paymentDocType,new PersianCalendar().GetYear(DateTime.Today));
                    int paymentDocId = InsertDocument(c,tx,paymentDocNo,paymentDocType,DateTime.Now,payeePartyId,amountRial,
                        "پرداخت مرتبط با هزینه؛ " + (description ?? ""));
                    using(var payCmd=new SQLiteCommand(@"INSERT INTO PaymentTransactions
(DocumentId,PartyId,PaymentDirection,Method,AmountRial,BankCode,Description)
VALUES(@d,@party,'PAYMENT',@method,@amount,@bank,@desc)",c,tx))
                    {payCmd.Parameters.AddWithValue("@d",paymentDocId);payCmd.Parameters.AddWithValue("@party",payeePartyId.Value);
                     payCmd.Parameters.AddWithValue("@method",paymentMethod);payCmd.Parameters.AddWithValue("@amount",amountRial);
                     payCmd.Parameters.AddWithValue("@bank",bankCode??"");payCmd.Parameters.AddWithValue("@desc",description??"");payCmd.ExecuteNonQuery();}
                    paymentId=Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
                    if(paymentMethod=="BANK_TRANSFER")
                    using(var bankTxn=new SQLiteCommand(@"INSERT INTO BankTransactions
(DocumentId,BankAccountId,PartyId,Direction,AmountRial,TransactionAt,PaymentTransactionId,Description)
VALUES(@d,@account,@party,'OUT',@amount,@at,@payment,@desc)",c,tx))
                    {bankTxn.Parameters.AddWithValue("@d",paymentDocId);bankTxn.Parameters.AddWithValue("@account",bankAccountId.Value);
                     bankTxn.Parameters.AddWithValue("@party",payeePartyId.Value);bankTxn.Parameters.AddWithValue("@amount",amountRial);
                     bankTxn.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));bankTxn.Parameters.AddWithValue("@payment",paymentId.Value);
                     bankTxn.Parameters.AddWithValue("@desc",description??"");bankTxn.ExecuteNonQuery();}
                }
                using(var cmd=new SQLiteCommand(@"INSERT INTO ExpenseDocuments
(DocumentId,ExpenseCategoryId,PayeePartyId,AmountRial,PaymentMethod,BankAccountId,PaymentTransactionId,CostCenterCode,Treatment,Description)
VALUES(@d,@cat,@party,@amount,@method,@bank,@payment,@cost,'COMPANY_EXPENSE',@desc)",c,tx))
                {
                    cmd.Parameters.AddWithValue("@d",docId);cmd.Parameters.AddWithValue("@cat",categoryId);
                    cmd.Parameters.AddWithValue("@party",payeePartyId.HasValue?(object)payeePartyId.Value:DBNull.Value);
                    cmd.Parameters.AddWithValue("@amount",amountRial);cmd.Parameters.AddWithValue("@method",paymentMethod);
                    cmd.Parameters.AddWithValue("@bank",bankAccountId.HasValue?(object)bankAccountId.Value:DBNull.Value);
                    cmd.Parameters.AddWithValue("@payment",paymentId.HasValue?(object)paymentId.Value:DBNull.Value);
                    cmd.Parameters.AddWithValue("@cost",costCenter??"");cmd.Parameters.AddWithValue("@desc",description??"");cmd.ExecuteNonQuery();
                }
                using(var cmd=new SQLiteCommand(@"INSERT INTO ExpenseLines(ExpenseDocumentId,LineNo,ExpenseCategoryId,Description,AmountRial,CostCenterCode)
VALUES(@d,1,@cat,@desc,@amount,@cost)",c,tx))
                {cmd.Parameters.AddWithValue("@d",docId);cmd.Parameters.AddWithValue("@cat",categoryId);cmd.Parameters.AddWithValue("@desc",description??"");cmd.Parameters.AddWithValue("@amount",amountRial);cmd.Parameters.AddWithValue("@cost",costCenter??"");cmd.ExecuteNonQuery();}
                Audit(c,tx,"EXPENSE_CREATE",docId,paymentMethod);
                tx.Commit();
                return docId;
            }
        }

        private static int CreateChequeEventDocument(SQLiteConnection c,SQLiteTransaction tx,int chequeId,string type,string notes)
        {
            string no=NextDocumentNo(c,tx,"CHEQUE_EVENT",new PersianCalendar().GetYear(DateTime.Today));
            return InsertDocument(c,tx,no,"CHEQUE_EVENT",DateTime.Now,null,0,notes+" | cheque="+chequeId+" | "+type);
        }

        private static void AddChequeEvent(SQLiteConnection c,SQLiteTransaction tx,int chequeId,string type,int? documentId,string notes,string referenceNo=null)
        {
            using(var cmd=new SQLiteCommand(@"INSERT INTO ChequeEvents(ChequeId,EventType,EventAt,ReferenceNo,Notes,CreatedBy,EventDocumentId,PostingStatus)
VALUES(@id,@type,@at,@ref,@notes,@user,@doc,'NOT_REQUIRED')",c,tx))
            {
                cmd.Parameters.AddWithValue("@id",chequeId);cmd.Parameters.AddWithValue("@type",type);
                cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@ref",referenceNo??"");cmd.Parameters.AddWithValue("@notes",notes??"");
                cmd.Parameters.AddWithValue("@user",Session.UserId);cmd.Parameters.AddWithValue("@doc",documentId.HasValue?(object)documentId.Value:DBNull.Value);cmd.ExecuteNonQuery();
            }
        }

        private static int InsertDocument(SQLiteConnection c,SQLiteTransaction tx,string no,string type,DateTime date,int? party,long amount,string notes)
        {
            using(var cmd=new SQLiteCommand(@"INSERT INTO Documents(DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,@type,@date,'REVIEW',@party,@amount,@notes,@user,@at,@key)",c,tx))
            {
                cmd.Parameters.AddWithValue("@no",no);cmd.Parameters.AddWithValue("@type",type);
                cmd.Parameters.AddWithValue("@date",date.ToString("o",CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@party",party.HasValue?(object)party.Value:DBNull.Value);
                cmd.Parameters.AddWithValue("@amount",amount);cmd.Parameters.AddWithValue("@notes",notes??"");
                cmd.Parameters.AddWithValue("@user",Session.UserId);cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@key",Guid.NewGuid().ToString("N"));cmd.ExecuteNonQuery();
            }
            return Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
        }

        private static string NextDocumentNo(SQLiteConnection c,SQLiteTransaction tx,string type,int year)
        {
            string key="DOC:"+type+":"+year.ToString(CultureInfo.InvariantCulture);
            using(var cmd=new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)",c,tx)){cmd.Parameters.AddWithValue("@k",key);cmd.ExecuteNonQuery();}
            using(var cmd=new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k",c,tx)){cmd.Parameters.AddWithValue("@k",key);cmd.ExecuteNonQuery();}
            using(var cmd=new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k",c,tx)){cmd.Parameters.AddWithValue("@k",key);return type+"-"+year.ToString(CultureInfo.InvariantCulture)+"-"+Convert.ToInt64(cmd.ExecuteScalar(),CultureInfo.InvariantCulture).ToString("D6",CultureInfo.InvariantCulture);}
        }

        private static void Audit(SQLiteConnection c,SQLiteTransaction tx,string action,int id,string detail)
        {
            using(var cmd=new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,'Finance',@id,@at,@detail)",c,tx))
            {cmd.Parameters.AddWithValue("@u",Session.UserId);cmd.Parameters.AddWithValue("@a",action);cmd.Parameters.AddWithValue("@id",id.ToString(CultureInfo.InvariantCulture));
             cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@detail",detail??"");cmd.ExecuteNonQuery();}
        }
    }
}