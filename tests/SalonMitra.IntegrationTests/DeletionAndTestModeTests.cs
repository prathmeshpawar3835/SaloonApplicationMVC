using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class DeletionAndTestModeTests(AppFixture app)
{
    private static IConfiguration Config(params (string, string)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Item1, v.Item2))).Build();

    [Fact]
    public async Task A_removed_customer_disappears_from_lists_but_keeps_history_and_frees_the_number()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio")).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        var customer = new Customer { TenantId = tenantId, FullName = "Remove Me", Mobile = "9877000123" };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        (customer.IsDeleted, customer.Mobile) = (true, $"del{customer.Id}");
        await db.SaveChangesAsync();

        Assert.False(await db.Customers.AnyAsync(c => c.Id == customer.Id));
        Assert.True(await db.Customers.IgnoreQueryFilters().AnyAsync(c => c.Id == customer.Id && c.IsDeleted));
        // The number can be used again.
        db.Customers.Add(new Customer { TenantId = tenantId, FullName = "Same Number", Mobile = "9877000123" });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task The_dummy_gateway_only_works_when_switched_on_and_signs_its_own_payments()
    {
        TestModes.Allowed = true;
        try
        {
            var off = new Razorpay(Config(), null!);
            Assert.False(off.IsDummy);
            Assert.Null(await off.CreateOrderAsync(10, "r"));

            var on = new Razorpay(Config(("Razorpay:Mode", "Dummy")), null!);
            Assert.True(on.IsDummy && on.IsConfigured && on.IsTestMode);
            var order = await on.CreateOrderAsync(10, "r");
            Assert.StartsWith("order_dummy_", order);
            Assert.False(on.VerifyPayment(order!, "pay_1", "forged"));

            TestModes.Allowed = false; // as in Production
            Assert.False(on.IsDummy);
        }
        finally { TestModes.Allowed = false; }
    }

    [Fact]
    public async Task Dummy_messages_are_marked_as_test_and_never_sent_when_not_allowed()
    {
        var config = Config(("Messaging:Mode", "Dummy"));
        TestModes.Allowed = true;
        try
        {
            var result = await new MessageSender(config, null!, NullLogger<MessageSender>.Instance).SendAsync(MessageChannel.Sms, "9000000000", null, "Code 123456");
            Assert.True(result.Sent);
            Assert.Contains("Test mode", result.Error);
            TestModes.Allowed = false;
            Assert.True((await new MessageSender(config, null!, NullLogger<MessageSender>.Instance).SendAsync(MessageChannel.Sms, "9000000000", null, "x")).NotConfigured);
        }
        finally { TestModes.Allowed = false; }
    }

    [Fact]
    public void Large_images_are_made_smaller_and_bad_data_is_kept_as_it_is()
    {
        using var bitmap = new SkiaSharp.SKBitmap(3000, 2000);
        bitmap.Erase(SkiaSharp.SKColors.Teal);
        using var data = SkiaSharp.SKImage.FromBitmap(bitmap).Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var shrunk = SalonMitra.Infrastructure.Services.FileService.Shrink(data.ToArray(), "image/png", 1600);
        using var check = SkiaSharp.SKBitmap.Decode(shrunk);
        Assert.Equal(1600, check.Width);
        Assert.InRange(check.Height, 1066, 1067);

        var junk = new byte[] { 1, 2, 3, 4 };
        Assert.Same(junk, SalonMitra.Infrastructure.Services.FileService.Shrink(junk, "image/png", 1600));
    }
}
