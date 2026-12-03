using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class WeighbridgeReadingInput
    {
        public decimal WeightKg { get; set; }
        public WeighbridgeReadingSource Source { get; set; }
        public bool IsStable { get; set; }
        public DateTime CapturedAt { get; set; }
        public string RawPayload { get; set; }
        public string DeviceCode { get; set; }
    }

    public sealed class WeighbridgeOperationInput
    {
        public int PartyId { get; set; }
        public int ProductId { get; set; }
        public string Direction { get; set; }
        public WeighbridgeEntryMode Mode { get; set; }
        public string PlateNumber { get; set; }
        public int? DriverPartyId { get; set; }
        public int BasketCount { get; set; }
        public DateTime OperationAt { get; set; }
        public string Notes { get; set; }
        public WeighbridgeReadingInput Loaded { get; set; }
        public WeighbridgeReadingInput Empty { get; set; }
        public WeighbridgeReadingInput Single { get; set; }
    }

    public sealed class WeighTicketRow
    {
        public int DocumentId { get; set; }
        public string DocumentNo { get; set; }
        public string DocumentDate { get; set; }
        public string PartyName { get; set; }
        public string VehicleNo { get; set; }
        public string DriverName { get; set; }
        public string ProductName { get; set; }
        public decimal GrossKg { get; set; }
        public decimal TareKg { get; set; }
        public decimal NetKg { get; set; }
        public string Direction { get; set; }
        public string Mode { get; set; }
        public string Status { get; set; }
    }

    /// <summary>Atomic weighbridge intake. All captures create REVIEW documents and never post stock or money.</summary>
    public static class WeighbridgeService
    {
        public static string CreateOperation(WeighbridgeOperationInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (input.PartyId <= 0) throw new ArgumentException("طرف حساب انتخاب نشده است.");
            if (input.ProductId <= 0) throw new ArgumentException("محصول انتخاب نشده است.");
            if (input.Direction != "IN" && input.Direction != "OUT")
                throw new ArgumentException("جهت عملیات باید IN یا OUT باشد.");
            if (input.BasketCount < 0) throw new ArgumentOutOfRangeException(nameof(input.BasketCount));
            if (input.OperationAt == DateTime.MinValue) throw new ArgumentException("تاریخ عملیات معتبر نیست.");

            decimal netKg;
            WeighbridgeCapture loadedCapture = null, emptyCapture = null, singleCapture = null;
            if (input.Mode == WeighbridgeEntryMode.Direct)
            {
                if (input.Loaded == null || input.Empty == null || input.Single != null)
                    throw new InvalidOperationException("در حالت مستقیم باید فقط وزن پُر و خالی ثبت شود.");
                if (string.IsNullOrWhiteSpace(input.PlateNumber))
                    throw new ArgumentException("شماره پلاک در باسکول مستقیم الزامی است.");
                loadedCapture = ToCapture(input, input.Loaded, WeighbridgeReadingKind.Loaded);
                emptyCapture = ToCapture(input, input.Empty, WeighbridgeReadingKind.Empty);
                loadedCapture.Validate();
                emptyCapture.Validate();
                WeighbridgePairMath.ValidatePair(input.PlateNumber, input.PlateNumber, input.PartyId, input.PartyId);
                netKg = WeighbridgePairMath.CalculateNet(input.Loaded.WeightKg, input.Empty.WeightKg);
            }
            else if (input.Mode == WeighbridgeEntryMode.Indirect)
            {
                if (input.Single == null || input.Loaded != null || input.Empty != null)
                    throw new InvalidOperationException("در حالت غیرمستقیم فقط یک وزن ثبت می‌شود.");
                if (!string.IsNullOrWhiteSpace(input.PlateNumber) || input.DriverPartyId.HasValue)
                    throw new InvalidOperationException("در حالت غیرمستقیم پلاک و راننده نباید ثبت شوند.");
                singleCapture = ToCapture(input, input.Single, WeighbridgeReadingKind.Single);
                singleCapture.Validate();
                netKg = input.Single.WeightKg;
            }
            else throw new ArgumentOutOfRangeException(nameof(input.Mode));

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsurePartyAndProduct(c, tx, input.PartyId, input.ProductId);
                if (input.DriverPartyId.HasValue)
                    EnsureParty(c, tx, input.DriverPartyId.Value);

                int? vehicleId = null;
                string normalizedPlate = null;
                if (input.Mode == WeighbridgeEntryMode.Direct)
                {
                    normalizedPlate = WeighbridgePairMath.NormalizePlate(input.PlateNumber);
                    if (string.IsNullOrWhiteSpace(normalizedPlate))
                        throw new ArgumentException("شماره پلاک معتبر نیست.");
                    vehicleId = GetOrCreateVehicle(c, tx, normalizedPlate);
                }

                int year = new PersianCalendar().GetYear(input.OperationAt);
                string type = input.Direction == "IN" ? "WEIGH_IN" : "WEIGH_OUT";
                string sequenceKey = "DOC:" + type + ":" + year.ToString(CultureInfo.InvariantCulture);
                long sequence = NextSequence(c, tx, sequenceKey);
                string number = (input.Direction == "IN" ? "WEIGH-IN-" : "WEIGH-OUT-") +
                    year.ToString(CultureInfo.InvariantCulture) + "-" + sequence.ToString("D6", CultureInfo.InvariantCulture);

                using (var cmd = new SQLiteCommand(@"INSERT INTO Documents
(DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,@type,@date,'REVIEW',@party,0,@notes,@user,@created,@key)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@no", number);
                    cmd.Parameters.AddWithValue("@type", type);
                    cmd.Parameters.AddWithValue("@date", input.OperationAt.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@party", input.PartyId);
                    cmd.Parameters.AddWithValue("@notes", input.Notes ?? "");
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@key", Guid.NewGuid().ToString("N"));
                    cmd.ExecuteNonQuery();
                }
                int documentId;
                using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                    documentId = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);

                long? loadedId = loadedCapture == null ? (long?)null : InsertReading(c, tx, loadedCapture, input.Loaded);
                long? emptyId = emptyCapture == null ? (long?)null : InsertReading(c, tx, emptyCapture, input.Empty);
                long? singleId = singleCapture == null ? (long?)null : InsertReading(c, tx, singleCapture, input.Single);

                using (var cmd = new SQLiteCommand(@"INSERT INTO WeighbridgeOperations
(Mode,Direction,PartyId,GrossReadingId,EmptyReadingId,SingleReadingId,NetWeightKg,BasketCount,Description,
 PlateNumber,VehicleId,DriverPartyId,ProductId,SourceDocumentId,Status,CreatedAt,CreatedBy)
VALUES(@mode,@direction,@party,@gross,@empty,@single,@net,@baskets,@description,
 @plate,@vehicle,@driver,@product,@document,'REVIEW',@created,@user)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@mode", input.Mode == WeighbridgeEntryMode.Direct ? "DIRECT" : "INDIRECT");
                    cmd.Parameters.AddWithValue("@direction", input.Direction);
                    cmd.Parameters.AddWithValue("@party", input.PartyId);
                    cmd.Parameters.AddWithValue("@gross", loadedId.HasValue ? (object)loadedId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@empty", emptyId.HasValue ? (object)emptyId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@single", singleId.HasValue ? (object)singleId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@net", netKg.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@baskets", input.BasketCount);
                    cmd.Parameters.AddWithValue("@description", input.Notes ?? "");
                    cmd.Parameters.AddWithValue("@plate", input.Mode == WeighbridgeEntryMode.Direct ? normalizedPlate : (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@vehicle", vehicleId.HasValue ? (object)vehicleId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@driver", input.DriverPartyId.HasValue ? (object)input.DriverPartyId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@product", input.ProductId);
                    cmd.Parameters.AddWithValue("@document", documentId);
                    cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,'CREATE_REVIEW','WeighbridgeOperation',@id,@t,@d)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@id", documentId.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@d", number + "; direction=" + input.Direction + "; mode=" + input.Mode + "; netKg=" + netKg.ToString(CultureInfo.InvariantCulture));
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                return number;
            }
        }

        public static string CreateTicket(int partyId, int productId, string vehicleNo, string driverName,
            decimal grossKg, decimal tareKg, DateTime ticketDate, string notes)
        {
            if (partyId <= 0) throw new ArgumentException("طرف حساب انتخاب نشده است.");
            if (productId <= 0) throw new ArgumentException("محصول انتخاب نشده است.");
            if (string.IsNullOrWhiteSpace(vehicleNo)) throw new ArgumentException("شماره خودرو الزامی است.");
            decimal netKg = WeightMath.Net(grossKg, tareKg);
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                int year = new PersianCalendar().GetYear(ticketDate);
                string key = "DOC:WEIGH:" + year.ToString(CultureInfo.InvariantCulture);
                long sequence = NextSequence(c, tx, key);
                string number = "WEIGH-" + year.ToString(CultureInfo.InvariantCulture) + "-" + sequence.ToString("D6", CultureInfo.InvariantCulture);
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
                int documentId;
                using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                    documentId = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand(@"INSERT INTO WeighTickets(DocumentId,VehicleNo,DriverName,ProductId,GrossKg,TareKg,NetKg)
VALUES(@id,@vehicle,@driver,@product,@gross,@tare,@net)", c, tx))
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
                WriteAudit(c, tx, documentId, number);
                tx.Commit();
                return number;
            }
        }

        public static List<WeighTicketRow> GetRecentTickets(int limit)
        {
            if (limit < 1 || limit > 1000) limit = 200;
            var rows = new List<WeighTicketRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT q.DocumentId,q.DocumentNo,q.DocumentDate,q.PartyName,q.VehicleNo,q.DriverName,
q.ProductName,q.GrossKg,q.TareKg,q.NetKg,q.Direction,q.Mode,q.Status
FROM (
 SELECT d.Id AS DocumentId,d.DocumentNo,d.DocumentDate,p.Name AS PartyName,
        COALESCE(wo.PlateNumber,'') AS VehicleNo,COALESCE(driver.Name,'') AS DriverName,
        COALESCE(pr.Name,'') AS ProductName,
        CASE WHEN wo.Mode='DIRECT' THEN gross.WeightKg ELSE single.WeightKg END AS GrossKg,
        CASE WHEN wo.Mode='DIRECT' THEN empty.WeightKg ELSE '0' END AS TareKg,
        wo.NetWeightKg AS NetKg,wo.Direction,wo.Mode,d.Status
 FROM WeighbridgeOperations wo
 JOIN Documents d ON d.Id=wo.SourceDocumentId
 JOIN Parties p ON p.Id=wo.PartyId
 LEFT JOIN Parties driver ON driver.Id=wo.DriverPartyId
 LEFT JOIN Products pr ON pr.Id=wo.ProductId
 LEFT JOIN WeighbridgeReadings gross ON gross.Id=wo.GrossReadingId
 LEFT JOIN WeighbridgeReadings empty ON empty.Id=wo.EmptyReadingId
 LEFT JOIN WeighbridgeReadings single ON single.Id=wo.SingleReadingId
 UNION ALL
 SELECT d.Id,d.DocumentNo,d.DocumentDate,p.Name,w.VehicleNo,w.DriverName,pr.Name,
        w.GrossKg,w.TareKg,w.NetKg,'—','LEGACY',d.Status
 FROM WeighTickets w JOIN Documents d ON d.Id=w.DocumentId
 JOIN Parties p ON p.Id=d.PartyId JOIN Products pr ON pr.Id=w.ProductId
) q ORDER BY q.DocumentId DESC LIMIT @limit", c))
            {
                cmd.Parameters.AddWithValue("@limit", limit);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        rows.Add(new WeighTicketRow {
                            DocumentId = r.GetInt32(0), DocumentNo = r.GetString(1),
                            DocumentDate = DateFormattingService.ToPersianDateTime(r.GetString(2)),
                            PartyName = r.GetString(3), VehicleNo = r.GetString(4), DriverName = r.GetString(5),
                            ProductName = r.GetString(6),
                            GrossKg = ParseDecimal(r.GetValue(7)), TareKg = ParseDecimal(r.GetValue(8)),
                            NetKg = ParseDecimal(r.GetValue(9)), Direction = r.GetString(10),
                            Mode = r.GetString(11), Status = r.GetString(12)
                        });
            }
            return rows;
        }

        private static WeighbridgeCapture ToCapture(WeighbridgeOperationInput operation, WeighbridgeReadingInput reading,
            WeighbridgeReadingKind kind)
        {
            return new WeighbridgeCapture {
                Mode = operation.Mode, ReadingKind = kind, Source = reading.Source,
                PartyId = operation.PartyId, WeightKg = reading.WeightKg, BasketCount = operation.BasketCount,
                Description = operation.Notes, PlateNumber = operation.Mode == WeighbridgeEntryMode.Direct ? operation.PlateNumber : null,
                DriverPartyId = operation.Mode == WeighbridgeEntryMode.Direct ? operation.DriverPartyId : null,
                DeviceCode = reading.DeviceCode, CapturedAt = reading.CapturedAt, IsStable = reading.IsStable
            };
        }

        private static long InsertReading(SQLiteConnection c, SQLiteTransaction tx, WeighbridgeCapture capture,
            WeighbridgeReadingInput input)
        {
            string key = Guid.NewGuid().ToString("N");
            using (var cmd = new SQLiteCommand(@"INSERT INTO WeighbridgeReadings
(Mode,ReadingKind,Source,WeightKg,IsStable,DeviceCode,RawPayload,PlateNumber,PartyId,DriverPartyId,CapturedAt,CapturedBy,SourceRecordKey,PayloadHash)
VALUES(@mode,@kind,@source,@weight,@stable,@device,@raw,@plate,@party,@driver,@captured,@user,@key,@hash)", c, tx))
            {
                cmd.Parameters.AddWithValue("@mode", capture.Mode == WeighbridgeEntryMode.Direct ? "DIRECT" : "INDIRECT");
                cmd.Parameters.AddWithValue("@kind", capture.ReadingKind == WeighbridgeReadingKind.Loaded ? "LOADED" :
                    capture.ReadingKind == WeighbridgeReadingKind.Empty ? "EMPTY" : "SINGLE");
                cmd.Parameters.AddWithValue("@source", capture.Source == WeighbridgeReadingSource.Hardware ? "HARDWARE" :
                    capture.Source == WeighbridgeReadingSource.Imported ? "IMPORTED" : "MANUAL");
                cmd.Parameters.AddWithValue("@weight", capture.WeightKg.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@stable", capture.IsStable ? 1 : 0);
                cmd.Parameters.AddWithValue("@device", (object)(capture.DeviceCode ?? ""));
                cmd.Parameters.AddWithValue("@raw", (object)(input.RawPayload ?? ""));
                cmd.Parameters.AddWithValue("@plate", string.IsNullOrWhiteSpace(capture.PlateNumber) ? (object)DBNull.Value : capture.PlateNumber);
                cmd.Parameters.AddWithValue("@party", capture.PartyId);
                cmd.Parameters.AddWithValue("@driver", capture.DriverPartyId.HasValue ? (object)capture.DriverPartyId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@captured", capture.CapturedAt.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@key", key);
                cmd.Parameters.AddWithValue("@hash", Hash(input.RawPayload ?? key));
                cmd.ExecuteNonQuery();
            }
            using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static long NextSequence(SQLiteConnection c, SQLiteTransaction tx, string key)
        {
            using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }
        }

        private static void EnsurePartyAndProduct(SQLiteConnection c, SQLiteTransaction tx, int partyId, int productId)
        {
            EnsureParty(c, tx, partyId);
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Products WHERE Id=@id AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", productId);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("محصول انتخاب‌شده معتبر یا فعال نیست.");
            }
        }

        private static void EnsureParty(SQLiteConnection c, SQLiteTransaction tx, int partyId)
        {
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Parties WHERE Id=@id AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", partyId);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("طرف حساب انتخاب‌شده معتبر یا فعال نیست.");
            }
        }

        private static int GetOrCreateVehicle(SQLiteConnection c, SQLiteTransaction tx, string plate)
        {
            string normalized = WeighbridgePairMath.NormalizePlate(plate);
            using (var cmd = new SQLiteCommand("SELECT Id FROM Vehicles WHERE PlateNumber=@p", c, tx))
            {
                cmd.Parameters.AddWithValue("@p", normalized);
                var existing = cmd.ExecuteScalar();
                if (existing != null && existing != DBNull.Value) return Convert.ToInt32(existing, CultureInfo.InvariantCulture);
            }
            using (var cmd = new SQLiteCommand("INSERT INTO Vehicles(PlateNumber,IsActive) VALUES(@p,1)", c, tx))
            {
                cmd.Parameters.AddWithValue("@p", normalized);
                cmd.ExecuteNonQuery();
            }
            using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static decimal ParseDecimal(object value)
        {
            decimal parsed;
            return decimal.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
                NumberStyles.Number, CultureInfo.InvariantCulture, out parsed) ? parsed : 0m;
        }

        private static string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }

        private static void WriteAudit(SQLiteConnection c, SQLiteTransaction tx, int documentId, string number)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,'CREATE_REVIEW','WeighTicket',@id,@t,@d)", c, tx))
            {
                cmd.Parameters.AddWithValue("@u", Session.UserId);
                cmd.Parameters.AddWithValue("@id", documentId.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@d", "Created " + number + "; no posting effect");
                cmd.ExecuteNonQuery();
            }
        }
    }
}