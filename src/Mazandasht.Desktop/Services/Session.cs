namespace Mazandasht.Desktop.Services
{
    public static class Session
    {
        public static int UserId { get; set; }
        public static string Username { get; set; }
        public static string DisplayName { get; set; }
        public static string Role { get; set; }
        public static bool IsAdministrator { get { return Role == "ADMIN"; } }
    }
}
