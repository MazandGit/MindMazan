using System;
using System.Collections.Generic;
using System.Data.SQLite;
using Mazandasht.Desktop.Models;

namespace Mazandasht.Desktop.Services
{
    /// <summary>Stores company identity in AppSettings so it is included in SQLite backups.</summary>
    public static class CompanyProfileService
    {
        private const string Prefix = "company.";
        public static CompanyProfile Load()
        {
            var profile=CompanyProfile.CreateDefault();
            var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            using(var connection=Database.Open())
            using(var command=new SQLiteCommand("SELECT SettingKey, SettingValue FROM AppSettings WHERE SettingKey LIKE @prefix",connection))
            {
                command.Parameters.AddWithValue("@prefix",Prefix+"%");
                using(var reader=command.ExecuteReader()) while(reader.Read()) values[reader.GetString(0)]=reader.GetString(1);
            }
            profile.DisplayName=Read(values,"displayName",profile.DisplayName);
            profile.LegalName=Read(values,"legalName",profile.LegalName);
            profile.Activity=Read(values,"activity",profile.Activity);
            profile.NationalId=Read(values,"nationalId",profile.NationalId);
            profile.RegistrationNumber=Read(values,"registrationNumber",profile.RegistrationNumber);
            profile.EconomicCode=Read(values,"economicCode",profile.EconomicCode);
            profile.Phone=Read(values,"phone",profile.Phone); profile.Mobile=Read(values,"mobile",profile.Mobile);
            profile.Email=Read(values,"email",profile.Email); profile.Website=Read(values,"website",profile.Website);
            profile.ManagerName=Read(values,"managerName",profile.ManagerName); profile.Address=Read(values,"address",profile.Address);
            var logo=Read(values,"logoBase64","");
            if(!string.IsNullOrWhiteSpace(logo)) { try { profile.LogoBytes=Convert.FromBase64String(logo); } catch(FormatException) { profile.LogoBytes=null; } }
            return profile;
        }
        public static void Save(CompanyProfile profile)
        {
            if(profile==null) throw new ArgumentNullException("profile");
            if(string.IsNullOrWhiteSpace(profile.DisplayName)) throw new ArgumentException("نام نمایشی شرکت الزامی است.");
            if(profile.DisplayName.Trim().Length>120) throw new ArgumentException("نام نمایشی شرکت نباید بیش از ۱۲۰ نویسه باشد.");
            if(profile.LogoBytes!=null && profile.LogoBytes.Length>2*1024*1024) throw new ArgumentException("حجم لوگو نباید بیش از ۲ مگابایت باشد.");
            var values=new Dictionary<string,string> {
                {"displayName",Clean(profile.DisplayName)},{"legalName",Clean(profile.LegalName)},{"activity",Clean(profile.Activity)},
                {"nationalId",Clean(profile.NationalId)},{"registrationNumber",Clean(profile.RegistrationNumber)},
                {"economicCode",Clean(profile.EconomicCode)},{"phone",Clean(profile.Phone)},{"mobile",Clean(profile.Mobile)},
                {"email",Clean(profile.Email)},{"website",Clean(profile.Website)},{"managerName",Clean(profile.ManagerName)},
                {"address",Clean(profile.Address)},{"logoBase64",profile.LogoBytes==null?"":Convert.ToBase64String(profile.LogoBytes)}
            };
            using(var connection=Database.Open())
            using(var transaction=connection.BeginTransaction())
            {
                foreach(var pair in values)
                using(var command=new SQLiteCommand("INSERT OR REPLACE INTO AppSettings(SettingKey, SettingValue) VALUES(@key, @value)",connection,transaction))
                {
                    command.Parameters.AddWithValue("@key",Prefix+pair.Key);
                    command.Parameters.AddWithValue("@value",pair.Value);
                    command.ExecuteNonQuery();
                }
                transaction.Commit();
            }
        }
        private static string Read(IDictionary<string,string> values,string key,string fallback)
        { string value; return values.TryGetValue(Prefix+key,out value)?value:fallback; }
        private static string Clean(string value) { return (value??"").Trim(); }
    }
}
