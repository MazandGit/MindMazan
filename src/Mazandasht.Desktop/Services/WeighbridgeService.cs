using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class WeighTicketRow
    {
        public int DocumentId { get; set; }
        public string DocumentNo { get; set; }
        public string DocumentDate { get; set; }
        public string PartyName { get; set; }
        public string VehicleNo { get; set; }
        public string DriverName { get; set; }
        public string ProductName { get; set; }
        public int PartyId {get;set;}
        public int ProductId {get;set;}
        public string RawDate {get;set;}
        public string Notes {get;set;}
        public bool CanEdit {get;set;}
        public string Direction { get; set; }
        public decimal GrossKg { get; set; }
        public decimal TareKg { get; set; }
        public decimal NetKg { get; set; }
        public decimal NetBeforeRoundingKg { get; set; }
        public string RoundingMode { get; set; }
        public string RoundingDirection { get; set; }
        public decimal RoundingStepKg { get; set; }
        public int RoundingDecimalPlaces { get; set; }
        public string Status { get; set; }
    }

    /// <summary>Atomic weigh-ticket intake. The ticket is REVIEW and has no stock or accounting posting.</summary>
    public static class WeighbridgeService
    {
        public static string CreateTicket(int partyId, int productId, string vehicleNo, string driverName,
            decimal grossKg, decimal tareKg, DateTime ticketDate, string notes)
        {
            return CreateTicket(partyId, productId, vehicleNo, driverName, grossKg, tareKg, ticketDate, notes,
                WeightRoundingPolicy.NoRounding(), WeighTicketDirection.Unclassified);
        }

        public static string CreateTicket(int partyId, int productId, string vehicleNo, string driverName,
            decimal grossKg, decimal tareKg, DateTime ticketDate, string notes, WeightRoundingPolicy roundingPolicy)
        {
            return CreateTicket(partyId, productId, vehicleNo, driverName, grossKg, tareKg, ticketDate, notes,
                roundingPolicy, WeighTicketDirection.Unclassified);
        }

        public static string CreateTicket(int partyId, int productId, string vehicleNo, string driverName,
            decimal grossKg, decimal tareKg, DateTime ticketDate, string notes, WeightRoundingPolicy roundingPolicy,
            WeighTicketDirection direction, WeighTicketRow editing = null)
        {
            if (partyId <= 0) throw new ArgumentException("طرف حساب انتخاب نشده است.");
            if (!Enum.IsDefined(typeof(WeighTicketDirection), direction))
                throw new ArgumentOutOfRangeException(nameof(direction));
            if (productId <= 0) throw new ArgumentException("محصول انتخاب نشده است.");
            if (string.IsNullOrWhiteSpace(vehicleNo)) throw new ArgumentException("شماره خودرو الزامی است.");
            if (roundingPolicy == null) roundingPolicy = WeightRoundingPolicy.NoRounding();
            decimal netBeforeRoundingKg = WeightMath.Net(grossKg, tareKg);
            decimal netKg = WeightMath.ApplyRounding(netBeforeRoundingKg, roundingPolicy);
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                int documentId;
                string number;
                if (editing != null)
                {
                    documentId = editing.DocumentId;
                    number = editing.DocumentNo;
                    using (var cmd = new SQLiteCommand(@"UPDATE Documents SET PartyId=@p,DocumentDate=@date,Notes=@notes WHERE Id=@id AND DocumentType='WEIGH' AND Status='REVIEW' AND (CreatedBy=@u OR @manager=1) AND Notes IS @oldNotes AND DocumentDate=@oldDate AND PartyId=@oldParty AND EXISTS(SELECT 1 FROM WeighTickets WHERE DocumentId=@id AND ProductId=@oldProduct AND VehicleNo=@oldVehicle AND DriverName IS @oldDriver AND GrossKg=@oldGross AND TareKg=@oldTare AND NetKg=@oldNet)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@p",partyId);cmd.Parameters.AddWithValue("@date",ticketDate.ToString("o",CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@notes",notes??"");
                        cmd.Parameters.AddWithValue("@id",documentId);cmd.Parameters.AddWithValue("@u",Session.UserId);cmd.Parameters.AddWithValue("@manager",Session.IsAdministrator||Session.Role=="MANAGER"?1:0);
                        cmd.Parameters.AddWithValue("@oldNotes",(object)editing.Notes??DBNull.Value);cmd.Parameters.AddWithValue("@oldDate",editing.RawDate);cmd.Parameters.AddWithValue("@oldParty",editing.PartyId);
                        cmd.Parameters.AddWithValue("@oldProduct",editing.ProductId);cmd.Parameters.AddWithValue("@oldVehicle",editing.VehicleNo);cmd.Parameters.AddWithValue("@oldDriver",editing.DriverName);
                        cmd.Parameters.AddWithValue("@oldGross",editing.GrossKg.ToString(CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@oldTare",editing.TareKg.ToString(CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@oldNet",editing.NetKg.ToString(CultureInfo.InvariantCulture));
                        if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("قبض تغییر کرده یا قابل اصلاح نیست. دفتر را تازه‌سازی کنید.");
                    }
                }
                else
                {
                int year = new PersianCalendar().GetYear(ticketDate);
                string key = "DOC:WEIGH:" + year.ToString(CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)", c, tx))
                { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
                using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k", c, tx))
                { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
                long sequence;
                using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k", c, tx))
                { cmd.Parameters.AddWithValue("@k", key); sequence = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }

                number = "WEIGH-" + year.ToString(CultureInfo.InvariantCulture) + "-" + sequence.ToString("D6", CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand(@"INSERT INTO Documents(DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,'WEIGH',@date,'REVIEW',@party,0,@notes,@user,@created,@key)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@no", number);
                    cmd.Parameters.AddWithValue("@date", ticketDate.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@party", partyId);
                    cmd.Parameters.AddWithValue("@notes", notes ?? "");
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@key", Guid.NewGuid().ToString("N"));
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                    documentId = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);

                }
                if (HasColumn(c, "WeighTickets", "Direction"))
                {
                    using (var cmd = new SQLiteCommand((editing == null ? "INSERT INTO WeighTickets(DocumentId,VehicleNo,DriverName,ProductId,GrossKg,TareKg,NetKg,Direction) VALUES(@id,@vehicle,@driver,@product,@gross,@tare,@net,@direction)" : "UPDATE WeighTickets SET VehicleNo=@vehicle,DriverName=@driver,ProductId=@product,GrossKg=@gross,TareKg=@tare,NetKg=@net,Direction=@direction WHERE DocumentId=@id"), c, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", documentId);
                        cmd.Parameters.AddWithValue("@vehicle", vehicleNo.Trim());
                        cmd.Parameters.AddWithValue("@driver", driverName ?? "");
                        cmd.Parameters.AddWithValue("@product", productId);
                        cmd.Parameters.AddWithValue("@gross", grossKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@tare", tareKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@net", netKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@direction", direction.ToString().ToUpperInvariant());
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    if (direction != WeighTicketDirection.Unclassified)
                        throw new InvalidOperationException("برای ثبت جهت ورود/خروج ابتدا مدیر باید مهاجرت ساختار را تأیید کند.");
                    using (var cmd = new SQLiteCommand((editing == null ? "INSERT INTO WeighTickets(DocumentId,VehicleNo,DriverName,ProductId,GrossKg,TareKg,NetKg) VALUES(@id,@vehicle,@driver,@product,@gross,@tare,@net)" : "UPDATE WeighTickets SET VehicleNo=@vehicle,DriverName=@driver,ProductId=@product,GrossKg=@gross,TareKg=@tare,NetKg=@net WHERE DocumentId=@id"), c, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", documentId);
                        cmd.Parameters.AddWithValue("@vehicle", vehicleNo.Trim());
                        cmd.Parameters.AddWithValue("@driver", driverName ?? "");
                        cmd.Parameters.AddWithValue("@product", productId);
                        cmd.Parameters.AddWithValue("@gross", grossKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@tare", tareKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@net", netKg.ToString(CultureInfo.InvariantCulture));
                        cmd.ExecuteNonQuery();
                    }
                }
                using (var cmd = new SQLiteCommand(@"INSERT OR REPLACE INTO WeighTicketRounding(DocumentId,NetBeforeRoundingKg,RoundingMode,RoundingDirection,DecimalPlaces,StepKg)
VALUES(@id,@raw,@mode,@direction,@places,@step)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    cmd.Parameters.AddWithValue("@raw", netBeforeRoundingKg.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@mode", roundingPolicy.Mode.ToString());
                    cmd.Parameters.AddWithValue("@direction", roundingPolicy.Direction.ToString());
                    cmd.Parameters.AddWithValue("@places", roundingPolicy.DecimalPlaces);
                    cmd.Parameters.AddWithValue("@step", roundingPolicy.StepKg.ToString(CultureInfo.InvariantCulture));
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@action,'WeighTicket',@id,@t,@d)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@id", documentId.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@action", editing == null ? "CREATE_REVIEW" : "EDIT_REVIEW");
                    cmd.Parameters.AddWithValue("@d", (editing == null ? "Created " : "Edited ") + number + "; no posting effect");
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                return number;
            }
        }

        public static List<WeighTicketRow> GetRecentTickets(int limit)
        {
            if (limit < 1 || limit > 1000) limit = 200;
            var rows = new List<WeighTicketRow>();
            using (var c = Database.Open())
            {
                string directionExpr = HasColumn(c, "WeighTickets", "Direction") ? "COALESCE(w.Direction,'UNCLASSIFIED')" : "'UNCLASSIFIED'";
                string sql = @"SELECT d.Id,d.DocumentNo,d.DocumentDate,p.Name,w.VehicleNo,w.DriverName,pr.Name," + directionExpr + @",w.GrossKg,w.TareKg,w.NetKg,
COALESCE(r.NetBeforeRoundingKg,w.NetKg),COALESCE(r.RoundingMode,'None'),COALESCE(r.RoundingDirection,'Nearest'),
COALESCE(r.StepKg,'1'),COALESCE(r.DecimalPlaces,3),d.Status,d.PartyId,w.ProductId,d.Notes,d.CreatedBy
FROM WeighTickets w
JOIN Documents d ON d.Id=w.DocumentId
JOIN Parties p ON p.Id=d.PartyId
JOIN Products pr ON pr.Id=w.ProductId
LEFT JOIN WeighTicketRounding r ON r.DocumentId=w.DocumentId
ORDER BY d.Id DESC LIMIT @limit";
                using (var cmd = new SQLiteCommand(sql, c))
                {
                    cmd.Parameters.AddWithValue("@limit", limit);
                    using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        rows.Add(new WeighTicketRow {
                            DocumentId=r.GetInt32(0), DocumentNo=r.GetString(1), DocumentDate=DateFormattingService.ToPersianDateTime(r.GetString(2)),
                            PartyName=r.GetString(3), VehicleNo=r.GetString(4), DriverName=r.GetString(5),
                            ProductName=r.GetString(6),
                            Direction=r.GetString(7) == "INBOUND" ? "ورود" : r.GetString(7) == "OUTBOUND" ? "خروج" : "طبقه‌بندی‌نشده",
                            GrossKg=decimal.Parse(r.GetString(8), CultureInfo.InvariantCulture),
                            TareKg=decimal.Parse(r.GetString(9), CultureInfo.InvariantCulture),
                            NetKg=decimal.Parse(r.GetString(10), CultureInfo.InvariantCulture),
                            NetBeforeRoundingKg=decimal.Parse(r.GetString(11), CultureInfo.InvariantCulture),
                            RoundingMode=r.GetString(12), RoundingDirection=r.GetString(13),
                            RoundingStepKg=decimal.Parse(r.GetString(14), CultureInfo.InvariantCulture),
                            RoundingDecimalPlaces=r.GetInt32(15), Status=r.GetString(16), PartyId=r.GetInt32(17),ProductId=r.GetInt32(18),Notes=r.IsDBNull(19)?null:r.GetString(19),RawDate=r.GetString(2),CanEdit=r.GetString(16)=="REVIEW" && (r.GetInt32(20)==Session.UserId || Session.IsAdministrator || Session.Role=="MANAGER")
                        });
                    }
            }
            return rows;
            }
        }

        private static bool HasColumn(SQLiteConnection c, string table, string column)
        {
            using (var cmd = new SQLiteCommand("PRAGMA table_info(" + table + ")", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    if (string.Equals(r["name"].ToString(), column, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

    }
}
