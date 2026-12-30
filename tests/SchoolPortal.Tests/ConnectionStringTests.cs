using Npgsql;
using SchoolPortal.Api.Shared.Database;

namespace SchoolPortal.Tests;

public class ConnectionStringTests
{
    [Theory]
    [InlineData("postgresql://ada:p%40ss%3A1@db.example/school", 5432, SslMode.Prefer)]
    [InlineData("postgres://ada:p%40ss%3A1@db.example:6543/school?sslmode=require", 6543, SslMode.Require)]
    [InlineData("postgresql://ada:p%40ss%3A1@db.example/school?sslmode=verify-full&channel_binding=require", 5432, SslMode.VerifyFull)]
    public void A_database_address_is_understood(string address, int port, SslMode ssl)
    {
        var read = new NpgsqlConnectionStringBuilder(ConnectionStrings.Read(address));

        Assert.Equal(("db.example", port, "school", "ada", "p@ss:1", ssl),
            (read.Host, read.Port, read.Database, read.Username, read.Password, read.SslMode));
    }

    [Fact]
    public void The_usual_format_is_not_changed() =>
        Assert.Equal("Host=localhost;Database=school", ConnectionStrings.Read("Host=localhost;Database=school"));

    [Fact]
    public void A_wrong_address_does_not_show_the_password()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ConnectionStrings.Read("postgresql://secret@db.example/school"));
        Assert.DoesNotContain("secret", error.Message);
    }
}
