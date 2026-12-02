namespace Mazandasht.Desktop.Models
{
    /// <summary>Editable tenant/company identity; distinct from the fixed MindMazand product name.</summary>
    public sealed class CompanyProfile
    {
        public string DisplayName { get; set; }
        public string LegalName { get; set; }
        public string Activity { get; set; }
        public string NationalId { get; set; }
        public string RegistrationNumber { get; set; }
        public string EconomicCode { get; set; }
        public string Phone { get; set; }
        public string Mobile { get; set; }
        public string Email { get; set; }
        public string Website { get; set; }
        public string ManagerName { get; set; }
        public string Address { get; set; }
        public byte[] LogoBytes { get; set; }
        public static CompanyProfile CreateDefault()
        {
            return new CompanyProfile { DisplayName="مازندشت", LegalName="", Activity="سورتینگ و بسته‌بندی محصولات کشاورزی",
                NationalId="", RegistrationNumber="", EconomicCode="", Phone="", Mobile="", Email="", Website="",
                ManagerName="", Address="", LogoBytes=null };
        }
    }
}
