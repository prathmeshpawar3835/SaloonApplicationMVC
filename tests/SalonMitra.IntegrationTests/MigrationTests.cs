using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.IntegrationTests;

public class MigrationTests
{
    [Fact]
    public async Task Existing_pickup_data_survives_the_reviewed_script_and_a_repeat_run()
    {
        var name = $"SalonMitraUpgradeTest_{Guid.NewGuid():N}";
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = Environment.GetEnvironmentVariable("SALONMITRA_TEST_SERVER") ?? @".\SQLEXPRESS",
            InitialCatalog = name, IntegratedSecurity = true, TrustServerCertificate = true
        };
        var tenant = Random.Shared.Next(1, 10000);
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connection.ConnectionString).Options, new FakeTenant(tenant));
        async Task Script(string file)
        {
            var sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Database", file + ".sql"));
            await db.Database.ExecuteSqlRawAsync(System.Text.RegularExpressions.Regex.Replace(sql, @"(?im)^GO\s*$", ""));
        }
        Assert.False(await db.Database.CanConnectAsync());
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261215180927_ShopStorefront");
            var request = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT dbo.Customers(TenantId, IsDeleted, FullName, Mobile, MarketingOptIn, LoyaltyPoints, NoSms, NoWhatsApp,
                    NoEmail, PortalVerified, FailedLogins, OtpAttempts, CreatedDate)
                VALUES ({tenant},0,N'Test buyer','9000000088',0,10,0,0,0,1,0,0,SYSUTCDATETIME());
                DECLARE @customer int = SCOPE_IDENTITY();
                INSERT dbo.ShopOrders(TenantId,BranchId,CustomerId,Number,Status,Subtotal,Tax,Total,RequestId,CreatedDate)
                VALUES ({tenant},1,@customer,'ORD-TEST',1,100,18,118,{request},SYSUTCDATETIME());
                DECLARE @order int = SCOPE_IDENTITY();
                INSERT dbo.ShopOrderLines(TenantId,ShopOrderId,ProductId,Name,Quantity,UnitPrice,GstPercent,Total,CreatedDate)
                VALUES ({tenant},@order,1,'Test item',2,50,18,118,SYSUTCDATETIME());
                """);
            await Script("pre-pickup");
            await Assert.ThrowsAsync<SqlException>(() => Script("post-pickup"));
            await Script("pickup-portal");
            await Script("pickup-portal");
            await Script("post-pickup");
            var order = await db.ShopOrders.Include(o => o.Customer).Include(o => o.Lines).SingleAsync();
            Assert.Equal(request, order.RequestId);
            Assert.Equal(118m, order.Total);
            Assert.Equal(18m, order.Tax);
            Assert.Equal(10, order.Customer!.LoyaltyPoints);
            Assert.Equal(order.Id, Assert.Single(order.Lines).ShopOrderId);
            Assert.Null(order.ReservedUntilUtc);
            Assert.Null(order.Customer.PortalSecurityStamp);
            Assert.Contains("20261216183707_PickupHoldsAndPortalSessions", await db.Database.GetAppliedMigrationsAsync());
        }
        finally
        {
            Assert.Equal(name, db.Database.GetDbConnection().Database);
            await db.Database.EnsureDeletedAsync();
        }
    }
}
