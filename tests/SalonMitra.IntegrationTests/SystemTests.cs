using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class SystemTests(AppFixture app)
{
    [Fact]
    public async Task Sign_ins_are_recorded_and_platform_screens_are_closed_to_others()
    {
        var admin = await app.SignInAsync(AppFixture.AdminEmail, "SuperAdmin");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/SuperAdmin/System")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/jobs")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Account/Sessions")).StatusCode);

        var stranger = app.Browser();
        Assert.NotEqual(HttpStatusCode.OK, (await stranger.GetAsync("/jobs")).StatusCode);
        var live = await stranger.PostAsync("/hubs/live/negotiate?negotiateVersion=1", null);
        Assert.NotEqual(HttpStatusCode.OK, live.StatusCode);

        await using var db = app.Db(new FakeTenant(null));
        Assert.True(await db.Logins.AnyAsync(l => l.Email == AppFixture.AdminEmail && l.Outcome == "Signed in"));
    }

    [Fact]
    public async Task A_backup_is_written_and_verified()
    {
        using var scope = app.Services.CreateScope();
        var run = await scope.ServiceProvider.GetRequiredService<BackupService>().RunAsync("Manual");

        Assert.True(run.Succeeded, run.Error);
        // Remove the file again; it is a throwaway test database.
        await using var db = app.Db(new FakeTenant(null));
        await db.Database.ExecuteSqlRawAsync("EXEC master.sys.xp_delete_file 0, {0}", run.Path);
    }
}
