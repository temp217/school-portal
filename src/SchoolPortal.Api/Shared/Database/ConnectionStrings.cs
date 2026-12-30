using Npgsql;

namespace SchoolPortal.Api.Shared.Database;

public static class ConnectionStrings
{
    /// <summary>
    /// Hosts such as Render give the database as postgresql://user:password@host/name, which Npgsql cannot
    /// read. Anything else is returned as it is.
    /// </summary>
    public static string Read(string value)
    {
        value = value.Trim();
        if (!value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
            && !value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase))
            return value;

        // The value holds a password, so it must not be in the message.
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.UserInfo.Split(':', 2) is not [var user, var password])
            throw new InvalidOperationException(
                "ConnectionStrings:Database is not a correct address. Use postgresql://user:password@host/name.");

        var result = new NpgsqlConnectionStringBuilder
        {
            Host = url.Host, Port = url.Port > 0 ? url.Port : 5432, Database = Uri.UnescapeDataString(url.AbsolutePath.Trim('/')),
            Username = Uri.UnescapeDataString(user), Password = Uri.UnescapeDataString(password)
        };
        // Such as ?sslmode=require
        foreach (var option in url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            if (option.Split('=', 2) is [var name, var setting])
                result[name switch { "sslmode" => "SSL Mode", "channel_binding" => "Channel Binding", _ => name }] =
                    Uri.UnescapeDataString(setting).Replace("-", "");
        return result.ConnectionString;
    }
}
