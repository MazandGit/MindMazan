using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Mazandasht.Desktop.Services
{
    public sealed class JournalLineRow
    {
        public string EntryNo { get; set; }
        public string EntryDate { get; set; }
        public string DocumentNo { get; set; }
        public string AccountCode { get; set; }
        public string AccountTitle { get; set; }
        public string PartyName { get; set; }
        public long DebitRial { get; set; }
        public long CreditRial { get; set; }
        public string Memo { get; set; }
    }

    public sealed class PostingResult
    {
        public long JournalEntryId { get; set; }
        public string EntryNo { get; set; }
        public long DebitRial { get; set; }
        public long CreditRial { get; set; }
    }

    /// <summary>Rule-driven, idempotent double-entry posting. No implicit/default account mapping exists.</summary>
    public static class AccountingPostingService
    {
        private sealed class RuleLine
        {
            public int AccountId;
            public string Side;
            public string AmountSource;
            public decimal Multiplier;
            public bool RequiresParty;
            public string CostCenter;
            public string Memo;
        }

        public static PostingResult PostApprovedDocument(int documentId)
        {
            if (!Session.IsAdministrator && Session.Role != "MANAGER")
                throw new UnauthorizedAccessException("ثبت قطعی دفتر کل فقط برای مدیر یا سرپرست مجاز است.");
            using (var c=Database.Open())
            using (var tx=c.BeginTransaction())
            {
                string docNo,type,date,status,notes;
                int? partyId;
                long amount;
                using(var cmd=new SQLiteCommand(@"SELECT DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,COALESCE(Notes,'')
FROM Documents WHERE Id=@id",c,tx))
                {
                    cmd.Parameters.AddWithValue("@id",documentId);
                    using(var r=cmd.ExecuteReader())
                    {
                        if(!r.Read()) throw new InvalidOperationException("سند پیدا نشد.");
                        docNo=r.GetString(0);type=r.GetString(1);date=r.GetString(2);status=r.GetString(3);
                        partyId=r.IsDBNull(4)?(int?)null:r.GetInt32(4);amount=r.GetInt64(5);notes=r.GetString(6);
                    }
                }
                if(status!="APPROVED") throw new InvalidOperationException("فقط سند تأییدشده قابل Posting است.");
                using(var cmd=new SQLiteCommand("SELECT Id,EntryNo,Status FROM JournalEntries WHERE DocumentId=@d",c,tx))
                {
                    cmd.Parameters.AddWithValue("@d",documentId);
                    using(var r=cmd.ExecuteReader())
                        if(r.Read())
                        {
                            if(r.GetString(2)=="POSTED") throw new InvalidOperationException("این سند قبلاً به دفتر کل ثبت شده است.");
                            throw new InvalidOperationException("برای سند یک پیش‌نویس دفتر روزنامه وجود دارد؛ ابتدا آن را بررسی کنید.");
                        }
                }
                var ruleLines=LoadActiveRule(c,tx,type);
                if(ruleLines.Count<2) throw new InvalidOperationException("برای نوع سند "+type+" قاعده Posting فعال و تأییدشده تعریف نشده است.");
                long debit=0,credit=0;
                var values=new List<Tuple<RuleLine,long>>();
                foreach(var line in ruleLines)
                {
                    long baseAmount=ResolveAmount(c,tx,documentId,type,amount,line.AmountSource);
                    long value=checked((long)decimal.Round(baseAmount*line.Multiplier,0,MidpointRounding.AwayFromZero));
                    if(value<0) throw new InvalidOperationException("مبلغ خط Posting منفی است.");
                    if(value==0) continue;
                    if(line.RequiresParty && !partyId.HasValue)
                        throw new InvalidOperationException("قاعده Posting به طرف حساب نیاز دارد ولی سند فاقد طرف حساب است.");
                    if(line.Side=="DEBIT") debit=checked(debit+value); else credit=checked(credit+value);
                    values.Add(Tuple.Create(line,value));
                }
                if(debit<=0 || debit!=credit)
                    throw new InvalidOperationException("سند متوازن نیست؛ بدهکار "+debit+" و بستانکار "+credit+" ریال.");
                string entryNo=NextEntryNo(c,tx,date);
                using(var cmd=new SQLiteCommand(@"INSERT INTO JournalEntries
(EntryNo,EntryDate,DocumentId,SourceDocumentType,Status,IdempotencyKey,Description,CreatedAt,CreatedBy)
VALUES(@no,@date,@doc,@type,'DRAFT',@key,@desc,@at,@user)",c,tx))
                {
                    cmd.Parameters.AddWithValue("@no",entryNo);cmd.Parameters.AddWithValue("@date",date);
                    cmd.Parameters.AddWithValue("@doc",documentId);cmd.Parameters.AddWithValue("@type",type);
                    cmd.Parameters.AddWithValue("@key","POST:"+documentId.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@desc",notes);cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user",Session.UserId);cmd.ExecuteNonQuery();
                }
                long journalId=Convert.ToInt64(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
                int lineNo=0;
                foreach(var value in values)
                {
                    lineNo++;var line=value.Item1;long money=value.Item2;
                    using(var cmd=new SQLiteCommand(@"INSERT INTO JournalLines
(JournalEntryId,LineNo,AccountId,PartyId,DebitRial,CreditRial,CostCenterCode,Memo)
VALUES(@entry,@line,@account,@party,@debit,@credit,@cost,@memo)",c,tx))
                    {
                        cmd.Parameters.AddWithValue("@entry",journalId);cmd.Parameters.AddWithValue("@line",lineNo);
                        cmd.Parameters.AddWithValue("@account",line.AccountId);
                        cmd.Parameters.AddWithValue("@party",line.RequiresParty&&partyId.HasValue?(object)partyId.Value:DBNull.Value);
                        cmd.Parameters.AddWithValue("@debit",line.Side=="DEBIT"?money:0L);
                        cmd.Parameters.AddWithValue("@credit",line.Side=="CREDIT"?money:0L);
                        cmd.Parameters.AddWithValue("@cost",(object)line.CostCenter??DBNull.Value);
                        cmd.Parameters.AddWithValue("@memo",line.Memo??docNo);cmd.ExecuteNonQuery();
                    }
                }
                using(var cmd=new SQLiteCommand(@"UPDATE JournalEntries SET Status='POSTED',PostedAt=@at,PostedBy=@user WHERE Id=@id AND Status='DRAFT'",c,tx))
                {
                    cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user",Session.UserId);cmd.Parameters.AddWithValue("@id",journalId);
                    if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("تغییر وضعیت دفتر روزنامه ناموفق بود.");
                }
                using(var cmd=new SQLiteCommand("UPDATE Documents SET Status='POSTED' WHERE Id=@id AND Status='APPROVED'",c,tx))
                {cmd.Parameters.AddWithValue("@id",documentId);if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("وضعیت سند در حین Posting تغییر کرده است.");}
                Audit(c,tx,"POST","JournalEntry",journalId,"document="+docNo+";debit="+debit+";credit="+credit);
                tx.Commit();
                return new PostingResult{JournalEntryId=journalId,EntryNo=entryNo,DebitRial=debit,CreditRial=credit};
            }
        }

        public static IList<JournalLineRow> GetGeneralLedger(DateTime from,DateTime to,string accountCode)
        {
            if(to.Date<from.Date) throw new ArgumentException("بازه تاریخ نامعتبر است.");
            var rows=new List<JournalLineRow>();
            using(var c=Database.Open())
            using(var cmd=new SQLiteCommand(@"SELECT EntryNo,EntryDate,DocumentNo,AccountCode,AccountTitle,PartyName,DebitRial,CreditRial,Memo
FROM vw_GeneralLedger WHERE date(EntryDate)>=date(@from) AND date(EntryDate)<=date(@to)
AND (@account='' OR AccountCode=@account) ORDER BY EntryDate DESC,JournalEntryId DESC,AccountCode",c))
            {
                cmd.Parameters.AddWithValue("@from",from.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@to",to.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@account",accountCode??"");
                using(var r=cmd.ExecuteReader()) while(r.Read()) rows.Add(new JournalLineRow{
                    EntryNo=r.GetString(0),EntryDate=DateFormattingService.ToPersianDateTime(r.GetString(1)),
                    DocumentNo=r.GetString(2),AccountCode=r.GetString(3),AccountTitle=r.GetString(4),
                    PartyName=r.GetString(5),DebitRial=r.GetInt64(6),CreditRial=r.GetInt64(7),Memo=r.IsDBNull(8)?"":r.GetString(8)});
            }
            return rows;
        }

        public static IList<PendingDocumentRow> GetApprovedUnposted()
        {
            var rows=new List<PendingDocumentRow>();
            using(var c=Database.Open())
            using(var cmd=new SQLiteCommand(@"SELECT d.Id,d.DocumentNo,d.DocumentType,d.DocumentDate,COALESCE(p.Name,''),d.AmountRial,d.Status
FROM Documents d LEFT JOIN Parties p ON p.Id=d.PartyId
LEFT JOIN JournalEntries j ON j.DocumentId=d.Id
WHERE d.Status='APPROVED' AND j.Id IS NULL ORDER BY d.DocumentDate,d.Id",c))
            using(var r=cmd.ExecuteReader()) while(r.Read()) rows.Add(new PendingDocumentRow{
                Id=r.GetInt32(0),DocumentNo=r.GetString(1),DocumentType=r.GetString(2),
                DocumentDate=DateFormattingService.ToPersianDateTime(r.GetString(3)),PartyName=r.GetString(4),
                AmountRial=r.GetInt64(5),Status=r.GetString(6)});
            return rows;
        }

        private static List<RuleLine> LoadActiveRule(SQLiteConnection c,SQLiteTransaction tx,string type)
        {
            var result=new List<RuleLine>();
            using(var cmd=new SQLiteCommand(@"SELECT l.AccountId,l.Side,l.AmountSource,l.Multiplier,l.RequiresParty,l.CostCenterCode,l.MemoTemplate
FROM PostingRules r JOIN PostingRuleLines l ON l.PostingRuleId=r.Id
JOIN ChartOfAccounts a ON a.Id=l.AccountId AND a.IsActive=1 AND a.IsPostable=1
WHERE r.SourceDocumentType=@type AND r.IsActive=1 AND r.ApprovedBy IS NOT NULL ORDER BY l.LineNo",c,tx))
            {
                cmd.Parameters.AddWithValue("@type",type);
                using(var r=cmd.ExecuteReader()) while(r.Read())
                {
                    int account=r.GetInt32(0);string side=r.GetString(1);string source=r.GetString(2);
                    decimal multiplier=decimal.Parse(r.GetString(3),CultureInfo.InvariantCulture);
                    if(side!="DEBIT"&&side!="CREDIT") throw new InvalidOperationException("سمت حساب Posting Rule نامعتبر است.");
                    result.Add(new RuleLine{AccountId=account,Side=side,AmountSource=source,Multiplier=multiplier,
                        RequiresParty=r.GetInt32(4)==1,CostCenter=r.IsDBNull(5)?null:r.GetString(5),Memo=r.IsDBNull(6)?null:r.GetString(6)});
                }
            }
            return result;
        }

        private static long ResolveAmount(SQLiteConnection c,SQLiteTransaction tx,int documentId,string type,long documentAmount,string source)
        {
            if(source=="DOCUMENT_AMOUNT") return documentAmount;
            if(source=="PURCHASE_SUBTOTAL")
            {
                using(var cmd=new SQLiteCommand("SELECT SubtotalRial FROM PurchaseInvoices WHERE DocumentId=@d",c,tx))
                {cmd.Parameters.AddWithValue("@d",documentId);object v=cmd.ExecuteScalar();if(v==null)throw new InvalidOperationException("اطلاعات فاکتور خرید پیدا نشد.");return Convert.ToInt64(v,CultureInfo.InvariantCulture);}
            }
            if(source=="SALE_DECLARED_GROSS")
            {
                using(var cmd=new SQLiteCommand("SELECT DeclaredAmountRial FROM SaleInvoices WHERE DocumentId=@d",c,tx))
                {cmd.Parameters.AddWithValue("@d",documentId);object v=cmd.ExecuteScalar();if(v==null)throw new InvalidOperationException("اطلاعات فاکتور فروش پیدا نشد.");return Convert.ToInt64(v,CultureInfo.InvariantCulture);}
            }
            if(source=="SALE_COMMISSION")
            {
                using(var cmd=new SQLiteCommand("SELECT CommissionRial FROM SaleInvoices WHERE DocumentId=@d",c,tx))
                {cmd.Parameters.AddWithValue("@d",documentId);object v=cmd.ExecuteScalar();if(v==null)throw new InvalidOperationException("اطلاعات فاکتور فروش پیدا نشد.");return Convert.ToInt64(v,CultureInfo.InvariantCulture);}
            }
            if(source=="EXPENSE_AMOUNT")
            {
                using(var cmd=new SQLiteCommand("SELECT AmountRial FROM ExpenseDocuments WHERE DocumentId=@d",c,tx))
                {cmd.Parameters.AddWithValue("@d",documentId);object v=cmd.ExecuteScalar();if(v==null)throw new InvalidOperationException("سند هزینه پیدا نشد.");return Convert.ToInt64(v,CultureInfo.InvariantCulture);}
            }
            throw new InvalidOperationException("منبع مبلغ Posting Rule پشتیبانی نمی‌شود: "+source);
        }

        private static string NextEntryNo(SQLiteConnection c,SQLiteTransaction tx,string date)
        {
            DateTime d=DateTime.Parse(date,CultureInfo.InvariantCulture);
            int year=new PersianCalendar().GetYear(d);
            string key="JOURNAL:"+year.ToString(CultureInfo.InvariantCulture);
            using(var cmd=new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)",c,tx)){cmd.Parameters.AddWithValue("@k",key);cmd.ExecuteNonQuery();}
            using(var cmd=new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k",c,tx)){cmd.Parameters.AddWithValue("@k",key);cmd.ExecuteNonQuery();}
            using(var cmd=new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k",c,tx)){cmd.Parameters.AddWithValue("@k",key);return "JV-"+year.ToString(CultureInfo.InvariantCulture)+"-"+Convert.ToInt64(cmd.ExecuteScalar(),CultureInfo.InvariantCulture).ToString("D6",CultureInfo.InvariantCulture);}
        }

        private static void Audit(SQLiteConnection c,SQLiteTransaction tx,string action,string entity,long id,string detail)
        {
            using(var cmd=new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,@e,@id,@at,@detail)",c,tx))
            {cmd.Parameters.AddWithValue("@u",Session.UserId);cmd.Parameters.AddWithValue("@a",action);cmd.Parameters.AddWithValue("@e",entity);
             cmd.Parameters.AddWithValue("@id",id.ToString(CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@detail",detail??"");cmd.ExecuteNonQuery();}
        }
    }
}