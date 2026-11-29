using System;

namespace Mazandasht.Desktop.Models
{
    public sealed class UserCredential
    {
        public int Id { get; set; }
        public string Username { get; set; }
        public string DisplayName { get; set; }
        public string Role { get; set; }
        public byte[] Salt { get; set; }
        public byte[] Hash { get; set; }
        public int Iterations { get; set; }
    }

    public sealed class PartyRow
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public string NationalId { get; set; }
        public string Phone { get; set; }
        public string Address { get; set; }
        public string Status { get; set; }
    }

    public sealed class CatalogRow
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
    }

    public sealed class UserRow
    {
        public int Id { get; set; }
        public string Username { get; set; }
        public string DisplayName { get; set; }
        public string Role { get; set; }
        public string KeyPrefix { get; set; }
        public string Status { get; set; }
    }

    public sealed class DashboardStats
    {
        public int PendingDocuments { get; set; }
        public int TodayWeighTickets { get; set; }
        public decimal TodayNetKg { get; set; }
        public int ActiveParties { get; set; }
        public int ActiveBanks { get; set; }
    }
}
