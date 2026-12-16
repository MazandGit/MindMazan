using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using Mazandasht.Core;

namespace Mazandasht.Desktop.Services
{
    internal sealed class PayrollReview
    {
        internal long StaffId, Revision;
        internal string Code, Name, Unit;
        internal DateTime Start;
        internal long Days, Rate, Overtime, Benefits, Deductions, Opening, Advances, Paid;
        internal PayrollEstimate Calculate() => new PayrollEstimate(Start, Days, Rate, Overtime,
            Benefits, Deductions, Opening, Advances, Paid);
    }

    internal static class PayrollStore
    {
        private const string Schema = @"CREATE TABLE IF NOT EXISTS PayrollReviewV1(
 StaffId INTEGER NOT NULL REFERENCES StaffProfiles(Id), Period TEXT NOT NULL, Revision INTEGER NOT NULL CHECK(Revision>0),
 Code TEXT NOT NULL, FullName TEXT NOT NULL, Unit TEXT NOT NULL,
 Days INTEGER NOT NULL CHECK(Days BETWEEN 0 AND 31), Rate INTEGER NOT NULL CHECK(Rate>=0),
 Overtime INTEGER NOT NULL CHECK(Overtime>=0), Benefits INTEGER NOT NULL CHECK(Benefits>=0),
 Deductions INTEGER NOT NULL CHECK(Deductions>=0), Opening INTEGER NOT NULL,
 Advances INTEGER NOT NULL CHECK(Advances>=0), Paid INTEGER NOT NULL CHECK(Paid>=0),
 Actor INTEGER NOT NULL REFERENCES AppUsers(Id), SavedAt TEXT NOT NULL,
 Status TEXT NOT NULL DEFAULT 'REVIEW' CHECK(Status='REVIEW'),
 PRIMARY KEY(Period,StaffId,Revision));";
        private const string Latest = @"SELECT StaffId,Revision,Code,FullName,Unit,Days,Rate,Overtime,Benefits,Deductions,Opening,Advances,Paid
 FROM PayrollReviewV1 p WHERE Period=@period AND (@id=0 OR StaffId=@id)
 AND Revision=(SELECT MAX(q.Revision) FROM PayrollReviewV1 q WHERE q.Period=p.Period AND q.StaffId=p.StaffId)
 ORDER BY Unit,Code";
        private const string Append = @"INSERT INTO PayrollReviewV1
 (StaffId,Period,Revision,Code,FullName,Unit,Days,Rate,Overtime,Benefits,Deductions,Opening,Advances,Paid,Actor,SavedAt)
 SELECT @id,@period,@rev+1,@code,@name,@unit,@days,@rate,@ot,@benefits,@deduct,@opening,@adv,@paid,@actor,@time
 WHERE @rev=COALESCE((SELECT MAX(Revision) FROM PayrollReviewV1 WHERE Period=@period AND StaffId=@id),0)";
        private const string Audit = @"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
 VALUES(@actor,'PAYROLL_REVIEW','StaffProfile',@id,@time,@detail)";

        private static void Guard()
        {
            if (!StaffStore.Allowed) throw new UnauthorizedAccessException("دسترسی به پیش‌نویس حقوق مجاز نیست.");
        }
        private static string Key(DateTime start) => start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        internal static List<PayrollReview> Read(DateTime start, long id)
        {
            Guard();
            var items = new List<PayrollReview>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(Schema,c))
            {
                cmd.ExecuteNonQuery();
                cmd.CommandText = Latest;
                cmd.Parameters.AddWithValue("@period",Key(start));
                cmd.Parameters.AddWithValue("@id",id);
                using (var r = cmd.ExecuteReader())
                while (r.Read())
                    items.Add(new PayrollReview {
                        Start=start, StaffId=r.GetInt64(0), Revision=r.GetInt64(1), Code=r.GetString(2),
                        Name=r.GetString(3), Unit=r.GetString(4), Days=r.GetInt64(5), Rate=r.GetInt64(6),
                        Overtime=r.GetInt64(7), Benefits=r.GetInt64(8), Deductions=r.GetInt64(9),
                        Opening=r.GetInt64(10), Advances=r.GetInt64(11), Paid=r.GetInt64(12)
                    });
            }
            return items;
        }

        internal static void Save(PayrollReview p)
        {
            Guard();
            p.Calculate();
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            using (var cmd = new SQLiteCommand(Append,c,tx))
            {
                var a = cmd.Parameters;
                a.AddWithValue("@period",Key(p.Start));
                a.AddWithValue("@id",p.StaffId);
                a.AddWithValue("@rev",p.Revision);
                a.AddWithValue("@code",p.Code);
                a.AddWithValue("@name",p.Name);
                a.AddWithValue("@unit",p.Unit);
                a.AddWithValue("@days",p.Days);
                a.AddWithValue("@rate",p.Rate);
                a.AddWithValue("@ot",p.Overtime);
                a.AddWithValue("@benefits",p.Benefits);
                a.AddWithValue("@deduct",p.Deductions);
                a.AddWithValue("@opening",p.Opening);
                a.AddWithValue("@adv",p.Advances);
                a.AddWithValue("@paid",p.Paid);
                a.AddWithValue("@actor",Session.UserId);
                a.AddWithValue("@time",DateTime.UtcNow.ToString("o"));
                if (cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("نسخه جدیدتری ثبت شده است. ماه را دوباره بخوانید.");
                cmd.CommandText=Audit;
                a.AddWithValue("@detail",Key(p.Start)+" / "+(p.Revision+1));
                cmd.ExecuteNonQuery();
                tx.Commit();
                p.Revision++;
            }
        }
    }
}
