namespace StockAnalytics.Api.Configuration;

public static class AppConstants
{
    public static class Roles
    {
        public const string Admin = "Admin";
        public const string User = "User";
    }

    public static class Benchmarks
    {
        public const string Us = "^GSPC";
        public const string Eu = "^GDAXI";
    }

    public static class Periods
    {
        public const string Quarterly = "Q";
        public const string Annual = "FY";
    }

    public static class HttpClients
    {
        public const string YahooFinance = "YahooFinance";
        public const string Alpaca = "Alpaca";
        public const string Stooq = "Stooq";
        public const string SecEdgar = "SecEdgar";
    }
}