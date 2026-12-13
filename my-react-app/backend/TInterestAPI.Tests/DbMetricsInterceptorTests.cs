using Xunit;

namespace TInterestAPI.Tests;

public sealed class DbMetricsInterceptorTests
{
    [Theory]
    [InlineData("SELECT * FROM users", "select")]
    [InlineData("INSERT INTO users VALUES (1)", "insert")]
    [InlineData("UPDATE users SET name = @p0", "update")]
    [InlineData("DELETE FROM users WHERE id = @p0", "delete")]
    [InlineData("CREATE TABLE users (...)", "other")]
    [InlineData(null, "unknown")]
    public void Classifier_UsesFiniteOperationSet(string? sql, string expected)
    {
        Assert.Equal(expected, TInterestAPI.Services.DbMetricsInterceptor.Classify(sql));
        Assert.Equal(expected, MessengerService.Services.DbMetricsInterceptor.Classify(sql));
        Assert.Equal(expected, NotificationService.Services.DbMetricsInterceptor.Classify(sql));
    }
}
