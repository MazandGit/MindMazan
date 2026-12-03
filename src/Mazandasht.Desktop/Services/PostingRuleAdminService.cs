using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    public sealed class AccountOption
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public override string ToString(){return Code+" — "+Title;}
    }

    public static class PostingRuleAdminService
    {
        public static IList<AccountOption> GetPostableAccounts()
        {
            var rows=new List<AccountOption>();
            using(var c=Database.Open())using(var cmd=new SQLiteCommand("SELECT Id,AccountCode,Title FROM ChartOfAccounts WHERE IsActive=1 AND IsPostable=1 ORDER BY AccountCode",c))
            using(var r=cmd.ExecuteReader())while(r.Read())rows.Add(new AccountOption{Id=r.GetInt32(0),Code=r.GetString(1),Title=r.GetString(2)});
            return rows;
        }

        public static int CreateAccount(string code,string title,string type,string normalSide)
        {
            if(!Session.IsAdministrator)throw new UnauthorizedAccessException("تعریف کدینگ فقط برای مدیر اصلی مجاز است.");
            string[] types={"ASSET","LIABILITY","EQUITY","REVENUE","EXPENSE","CONTRA_ASSET","CONTRA_REVENUE"};
            if(string.IsNullOrWhiteSpace(code)||string.IsNullOrWhiteSpace(title)||Array.IndexOf(types,type)<0||
                (normalSide!="DEBIT"&&normalSide!="CREDIT"))throw new ArgumentException("مشخصات حساب معتبر نیست.");
            using(var c=Database.Open())using(var tx=c.BeginTransaction())
            {
                using(var cmd=new SQLiteCommand(@"INSERT INTO ChartOfAccounts(AccountCode,Title,AccountType,NormalSide,IsPostable,IsActive,IsSystemDefault)
VALUES(@code,@title,@type,@side,1,1,0)",c,tx))
                {cmd.Parameters.AddWithValue("@code",code.Trim());cmd.Parameters.AddWithValue("@title",title.Trim());cmd.Parameters.AddWithValue("@type",type);cmd.Parameters.AddWithValue("@side",normalSide);cmd.ExecuteNonQuery();}
                int id=Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
                tx.Commit();return id;
            }
        }

        public static void CreateSimpleApprovedRule(string sourceType,string title,int debitAccountId,int creditAccountId,string amountSource)
        {
            if(!Session.IsAdministrator)throw new UnauthorizedAccessException("تعریف قاعده Posting فقط برای مدیر اصلی مجاز است.");
            string[] sources={"DOCUMENT_AMOUNT","PURCHASE_SUBTOTAL","SALE_DECLARED_GROSS","SALE_COMMISSION","EXPENSE_AMOUNT"};
            if(string.IsNullOrWhiteSpace(sourceType)||string.IsNullOrWhiteSpace(title)||debitAccountId<=0||
                creditAccountId<=0||debitAccountId==creditAccountId||Array.IndexOf(sources,amountSource)<0)
                throw new ArgumentException("قاعده Posting نامعتبر است.");
            using(var c=Database.Open())using(var tx=c.BeginTransaction())
            {
                foreach(int accountId in new[]{debitAccountId,creditAccountId})
                using(var check=new SQLiteCommand("SELECT COUNT(*) FROM ChartOfAccounts WHERE Id=@id AND IsActive=1 AND IsPostable=1",c,tx))
                {check.Parameters.AddWithValue("@id",accountId);if(Convert.ToInt32(check.ExecuteScalar(),CultureInfo.InvariantCulture)!=1)throw new InvalidOperationException("هر دو حساب باید فعال و قابل ثبت باشند.");}
                string ruleCode="AUTO:"+sourceType.Trim().ToUpperInvariant();int version;
                using(var cmd=new SQLiteCommand("SELECT COALESCE(MAX(Version),0)+1 FROM PostingRules WHERE RuleCode=@code",c,tx))
                {cmd.Parameters.AddWithValue("@code",ruleCode);version=Convert.ToInt32(cmd.ExecuteScalar(),CultureInfo.InvariantCulture);}
                using(var cmd=new SQLiteCommand("UPDATE PostingRules SET IsActive=0 WHERE RuleCode=@code",c,tx))
                {cmd.Parameters.AddWithValue("@code",ruleCode);cmd.ExecuteNonQuery();}
                using(var cmd=new SQLiteCommand(@"INSERT INTO PostingRules(RuleCode,Version,SourceDocumentType,Title,IsActive,CreatedAt,CreatedBy,ApprovedAt,ApprovedBy,Notes)
VALUES(@code,@version,@type,@title,1,@at,@user,@at,@user,'Approved by administrator')",c,tx))
                {cmd.Parameters.AddWithValue("@code",ruleCode);cmd.Parameters.AddWithValue("@version",version);cmd.Parameters.AddWithValue("@type",sourceType.Trim().ToUpperInvariant());
                 cmd.Parameters.AddWithValue("@title",title.Trim());cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@user",Session.UserId);cmd.ExecuteNonQuery();}
                int ruleId=Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
                bool requiresParty=!string.Equals(sourceType,"EXPENSE",StringComparison.OrdinalIgnoreCase);
                InsertLine(c,tx,ruleId,1,debitAccountId,"DEBIT",amountSource,requiresParty);
                InsertLine(c,tx,ruleId,2,creditAccountId,"CREDIT",amountSource,requiresParty);
                tx.Commit();
            }
        }

        private static void InsertLine(SQLiteConnection c,SQLiteTransaction tx,int ruleId,int line,int account,string side,string source,bool requiresParty)
        {
            using(var cmd=new SQLiteCommand(@"INSERT INTO PostingRuleLines(PostingRuleId,LineNo,AccountId,Side,AmountSource,Multiplier,RequiresParty,MemoTemplate)
VALUES(@r,@n,@a,@side,@source,'1',@party,'Source document')",c,tx))
            {cmd.Parameters.AddWithValue("@r",ruleId);cmd.Parameters.AddWithValue("@n",line);cmd.Parameters.AddWithValue("@a",account);
             cmd.Parameters.AddWithValue("@side",side);cmd.Parameters.AddWithValue("@source",source);cmd.Parameters.AddWithValue("@party",requiresParty?1:0);cmd.ExecuteNonQuery();}
        }
    }
}