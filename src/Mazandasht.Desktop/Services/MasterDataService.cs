using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using Mazandasht.Desktop.Models;

namespace Mazandasht.Desktop.Services
{
    /// <summary>Central registry for editable lookup/master data. Codes remain stable; labels may change.</summary>
    public static class MasterDataService
    {
        private static string NextCode(SQLiteConnection c, SQLiteTransaction tx, string table, string prefix)
        {
            long next;
            using (var cmd = new SQLiteCommand("SELECT COALESCE(MAX(Id),0)+1 FROM " + table, c, tx))
                next = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            int width = prefix == "PRD" ? 6 : 3;
            return prefix + next.ToString("D" + width.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        public static string CreateBank(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("نام بانک الزامی است.");
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                var code = NextCode(c, tx, "Banks", "BANK");
                using (var cmd = new SQLiteCommand("INSERT INTO Banks(Code,Name,IsSystemDefault) VALUES(@c,@n,0)", c, tx))
                { cmd.Parameters.AddWithValue("@c", code); cmd.Parameters.AddWithValue("@n", name.Trim()); cmd.ExecuteNonQuery(); }
                tx.Commit();
                return code;
            }
        }

        public static string CreateProductGroup(string name, int? parentId)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("عنوان گروه محصول الزامی است.");
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                var code = NextCode(c, tx, "ProductGroups", "PG");
                using (var cmd = new SQLiteCommand("INSERT INTO ProductGroups(Code,Name,ParentId,IsSystemDefault) VALUES(@c,@n,@p,0)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@c", code);
                    cmd.Parameters.AddWithValue("@n", name.Trim());
                    cmd.Parameters.AddWithValue("@p", parentId.HasValue ? (object)parentId.Value : DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                return code;
            }
        }

        public static string CreateProduct(string name, int groupId, string baseUnit)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("نام محصول الزامی است.");
            if (groupId <= 0) throw new ArgumentException("گروه محصول انتخاب نشده است.");
            if (string.IsNullOrWhiteSpace(baseUnit)) throw new ArgumentException("واحد پایه الزامی است.");
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                var code = NextCode(c, tx, "Products", "PRD");
                using (var cmd = new SQLiteCommand("INSERT INTO Products(Code,Name,GroupId,BaseUnit) VALUES(@c,@n,@g,@u)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@c", code);
                    cmd.Parameters.AddWithValue("@n", name.Trim());
                    cmd.Parameters.AddWithValue("@g", groupId);
                    cmd.Parameters.AddWithValue("@u", baseUnit.Trim());
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                return code;
            }
        }

        public static string CreateOperationType(string name, string category)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(category))
                throw new ArgumentException("عنوان و گروه عملیات الزامی است.");
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                var code = NextCode(c, tx, "OperationTypes", "OP");
                using (var cmd = new SQLiteCommand("INSERT INTO OperationTypes(Code,Name,Category,IsSystemDefault) VALUES(@c,@n,@g,0)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@c", code);
                    cmd.Parameters.AddWithValue("@n", name.Trim());
                    cmd.Parameters.AddWithValue("@g", category.Trim().ToUpperInvariant());
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                return code;
            }
        }

        public static List<CatalogRow> GetProductGroups()
        {
            var rows = new List<CatalogRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT g.Id,g.Code,g.Name,COALESCE(p.Name,'گروه اصلی')
FROM ProductGroups g LEFT JOIN ProductGroups p ON p.Id=g.ParentId
WHERE g.IsActive=1 ORDER BY g.Code", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new CatalogRow { Id=r.GetInt32(0), Code=r.GetString(1), Name=r.GetString(2), Category=r.GetString(3) });
            return rows;
        }

        public static List<CatalogRow> GetProducts()
        {
            var rows = new List<CatalogRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT p.Id,p.Code,p.Name,g.Name
FROM Products p INNER JOIN ProductGroups g ON g.Id=p.GroupId
WHERE p.IsActive=1 ORDER BY p.Code", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new CatalogRow { Id=r.GetInt32(0), Code=r.GetString(1), Name=r.GetString(2), Category=r.GetString(3) });
            return rows;
        }

        public static void SetPartyActive(int partyId, bool active)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("UPDATE Parties SET IsActive=@a WHERE Id=@id", c))
            { cmd.Parameters.AddWithValue("@a", active ? 1 : 0); cmd.Parameters.AddWithValue("@id", partyId); cmd.ExecuteNonQuery(); }
        }

        public static void UpdateParty(int partyId, string name, string nationalId, string phone, string address)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("نام شخص الزامی است.");
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"UPDATE Parties SET Name=@n,NationalId=@m,Phone=@p,Address=@a WHERE Id=@id", c))
            {
                cmd.Parameters.AddWithValue("@n", name.Trim());
                cmd.Parameters.AddWithValue("@m", nationalId ?? "");
                cmd.Parameters.AddWithValue("@p", phone ?? "");
                cmd.Parameters.AddWithValue("@a", address ?? "");
                cmd.Parameters.AddWithValue("@id", partyId);
                if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("طرف حساب پیدا نشد.");
            }
        }
    }
}
