using System.Net;
using System.Text;
using System.Text.Json;
using BidHub.Catalog.Domain;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using Microsoft.Net.Http.Headers;
using NetVips;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class LotPhotoTests(CatalogDatabaseFixture stores)
{
    private const int Megabyte = 1024 * 1024;

    [Fact]
    public async Task Photo_is_saved_upright_in_several_sizes_without_metadata()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var original = TestPhotos.JpegFromPhone(3000, 2000);
        Assert.Contains("SecretPhone", Encoding.Latin1.GetString(original), StringComparison.Ordinal);

        using var response = await api.UploadAsync(seller, await api.CreateLotAsync(seller), original);
        var sources = (await CatalogApi.ReadOkAsync(response)).GetProperty("photos")[0].GetProperty("sources");

        Assert.Equal([(213, 320), (427, 640), (854, 1280), (1707, 2560)], sources.EnumerateArray().Select(ReadSize));

        foreach (var source in sources.EnumerateArray())
        {
            var content = await ReadPhotoAsync(api, source.GetProperty("url").GetString()!, seller);
            using var image = Image.NewFromBuffer(content);
            Assert.Equal(ReadSize(source), (image.Width, image.Height));
            Assert.DoesNotContain(image.GetFields(), IsMetadata);
            Assert.DoesNotContain("SecretPhone", Encoding.Latin1.GetString(content), StringComparison.Ordinal);
            var top = image.Getpoint(image.Width / 2, image.Height / 4);
            var bottom = image.Getpoint(image.Width / 2, image.Height * 3 / 4);
            Assert.True(top[0] > 180 && top[2] < 80, "The top must be red.");
            Assert.True(bottom[2] > 180 && bottom[0] < 80, "The bottom must be blue.");
        }
    }

    [Theory]
    [InlineData("jpeg")]
    [InlineData("progressive-jpeg")]
    [InlineData("png")]
    [InlineData("webp")]
    public async Task Small_photo_is_accepted_and_not_enlarged(string type)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var photo = type switch
        {
            "jpeg" => TestPhotos.Jpeg(800, 600),
            "progressive-jpeg" => TestPhotos.ProgressiveJpeg(800, 600),
            "png" => TestPhotos.Png(800, 600),
            _ => TestPhotos.Webp(800, 600),
        };

        using var response = await api.UploadAsync(seller, await api.CreateLotAsync(seller), photo);
        var sources = (await CatalogApi.ReadOkAsync(response)).GetProperty("photos")[0].GetProperty("sources");

        Assert.Equal([(320, 240), (640, 480), (800, 600)], sources.EnumerateArray().Select(ReadSize));
    }

    [Theory]
    [InlineData("object", "Cutout")]
    [InlineData("standing-on-the-edge", "Cutout")]
    [InlineData("opaque", "Photo")]
    [InlineData("few-pixels", "Photo")]
    [InlineData("hole", "Photo")]
    [InlineData("one-side", "Photo")]
    [InlineData("invisible", "Photo")]
    public async Task Only_a_transparent_background_makes_a_cutout(string image, string kind)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var photo = image switch
        {
            "object" => TestPhotos.PngWithOpaqueArea(150, 60, 300, 480),
            "standing-on-the-edge" => TestPhotos.PngWithOpaqueArea(100, 60, 400, 540),
            "opaque" => TestPhotos.PngWithOpaqueArea(0, 0, 600, 600),
            "few-pixels" => TestPhotos.PngWithOpaqueArea(2, 2, 596, 596),
            "hole" => TestPhotos.PngWithClearArea(150, 150, 300, 300),
            "one-side" => TestPhotos.PngWithOpaqueArea(200, 0, 400, 600),
            _ => TestPhotos.PngWithClearArea(0, 0, 600, 600),
        };

        using var response = await api.UploadAsync(seller, await api.CreateLotAsync(seller), photo);

        var saved = (await CatalogApi.ReadOkAsync(response)).GetProperty("photos")[0];
        Assert.Equal(kind, saved.GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("normalMapUrl").ValueKind);
    }

    [Theory]
    [InlineData("empty", HttpStatusCode.UnsupportedMediaType, "photo_type_not_supported")]
    [InlineData("html", HttpStatusCode.UnsupportedMediaType, "photo_type_not_supported")]
    [InlineData("svg", HttpStatusCode.UnsupportedMediaType, "photo_type_not_supported")]
    [InlineData("gif", HttpStatusCode.UnsupportedMediaType, "photo_type_not_supported")]
    [InlineData("fake-jpeg", HttpStatusCode.UnprocessableEntity, "photo_damaged")]
    [InlineData("truncated-jpeg", HttpStatusCode.UnprocessableEntity, "photo_damaged")]
    [InlineData("truncated-png", HttpStatusCode.UnprocessableEntity, "photo_damaged")]
    [InlineData("small", HttpStatusCode.UnprocessableEntity, "photo_too_small")]
    [InlineData("wide", HttpStatusCode.UnprocessableEntity, "photo_too_many_pixels")]
    [InlineData("bomb", HttpStatusCode.UnprocessableEntity, "photo_too_many_pixels")]
    [InlineData("many-scans", HttpStatusCode.UnprocessableEntity, "photo_too_complex")]
    [InlineData("animated", HttpStatusCode.UnprocessableEntity, "photo_animated")]
    [InlineData("animated-bomb", HttpStatusCode.UnprocessableEntity, "photo_too_many_pixels")]
    [InlineData("heavy", HttpStatusCode.RequestEntityTooLarge, "payload_too_large")]
    public async Task Unsuitable_file_is_rejected_and_leaves_nothing(string file, HttpStatusCode expected, string code)
    {
        await using var api = await CatalogApi.StartAsync(
            stores, settings: new() { ["Catalog:Photos:MaximumPixels"] = "4000000" });
        var seller = api.NewToken(Role.Seller);
        var lot = await api.ReadOwnAsync(seller, await api.CreateLotAsync(seller));
        var content = file switch
        {
            "empty" => [],
            "html" => "<!doctype html><script>alert(1)</script>"u8.ToArray(),
            "svg" => "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"600\" height=\"600\"/>"u8.ToArray(),
            "gif" => [.. "GIF89a"u8, .. new byte[100]],
            "fake-jpeg" => [0xFF, 0xD8, 0xFF, 0xE0, .. "<script>alert(1)</script>"u8],
            "truncated-jpeg" => TestPhotos.Jpeg(1000, 1000)[..^2000],
            "truncated-png" => TestPhotos.NoisyPng(600, 600)[..200_000],
            "small" => TestPhotos.Jpeg(1000, 499),
            "wide" => TestPhotos.FlatPng(12_001, 500),
            "bomb" => TestPhotos.FlatPng(11_000, 11_000),
            "many-scans" => TestPhotos.JpegWithManyScans(600, 600, 40),
            "animated" => TestPhotos.AnimatedWebp(600, 600, 3),
            "animated-bomb" => TestPhotos.AnimatedWebp(1000, 1000, 5),
            _ => new byte[(20 * Megabyte) + 1],
        };

        using var response = await api.UploadAsync(seller, lot, content);

        await response.AssertProblemAsync(expected, code);
        Assert.Equal(lot.GetRawText(), (await api.ReadOwnAsync(seller, lot)).GetRawText());
        Assert.Empty(api.ReadStoredPhotoIds());
        Assert.Empty(api.ReadIncomingFiles());
    }

    [Fact]
    public async Task Only_the_upload_endpoint_accepts_a_large_body()
    {
        await using var api = await CatalogApi.StartAsync(stores, useKestrel: true);
        var seller = api.NewToken(Role.Seller);
        var id = CatalogApi.Id(await api.CreateLotAsync(seller));
        var large = TestPhotos.NoisyPng(1000, 1000);
        Assert.True(large.Length > 64 * 1024);

        using var accepted = await SendAsync($"/api/lots/{id}/photos", large);
        using var tooLarge = await SendAsync($"/api/lots/{id}/photos", new byte[(20 * Megabyte) + 1]);
        using var other = await api.SendAsync(
            HttpMethod.Put, $"/api/lots/{id}/photos/order", seller, new { version = 2, photoIds = new string('x', 65 * 1024) });

        await CatalogApi.ReadOkAsync(accepted);
        await tooLarge.AssertProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
        await other.AssertProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");

        async Task<HttpResponseMessage> SendAsync(string path, byte[] body)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Content = new ByteArrayContent(body);
            request.Headers.Authorization = new("Bearer", seller);
            request.Headers.ExpectContinue = true;

            return await api.Client.SendAsync(request, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Owner_orders_and_removes_photos()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateReadyLotAsync(seller);
        using var second = await api.UploadAsync(seller, lot, TestPhotos.Small);
        using var third = await api.UploadAsync(seller, lot, TestPhotos.Small);
        lot = await CatalogApi.ReadOkAsync(third);
        var ids = CatalogApi.PhotoIds(lot);
        Assert.Equal(3, ids.Length);

        foreach (var wrong in new Guid[][] { [], [ids[0], ids[1]], [ids[0], ids[1], ids[1]], [ids[0], ids[1], Guid.NewGuid()] })
        {
            using var rejected = await api.OrderPhotosAsync(seller, lot, wrong);
            await rejected.AssertProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        }

        using var ordered = await api.OrderPhotosAsync(seller, lot, ids[2], ids[0], ids[1]);
        var reordered = await CatalogApi.ReadOkAsync(ordered);
        Assert.Equal([ids[2], ids[0], ids[1]], CatalogApi.PhotoIds(reordered));
        using var staleOrder = await api.OrderPhotosAsync(seller, lot, ids);
        await staleOrder.AssertProblemAsync(HttpStatusCode.Conflict, "lot_changed");
        using var staleRemoval = await api.RemovePhotoAsync(seller, lot, ids[0]);
        await staleRemoval.AssertProblemAsync(HttpStatusCode.Conflict, "lot_changed");
        using var unknown = await api.RemovePhotoAsync(seller, reordered, Guid.NewGuid());
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "photo_not_found");

        using var removed = await api.RemovePhotoAsync(seller, reordered, ids[2]);
        Assert.Equal([ids[0], ids[1]], CatalogApi.PhotoIds(await CatalogApi.ReadOkAsync(removed)));
        Assert.Equal(ids[..2].Order(), api.ReadStoredPhotoIds());
    }

    [Fact]
    public async Task Files_are_deleted_with_the_lot()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var kept = await api.CreateReadyLotAsync(seller);
        var lot = await api.CreateReadyLotAsync(seller);

        using var stale = await api.SendAsync(HttpMethod.Delete, $"/api/lots/{CatalogApi.Id(lot)}?version=1", seller);
        await stale.AssertProblemAsync(HttpStatusCode.Conflict, "lot_changed");
        Assert.Equal(2, api.ReadStoredPhotoIds().Length);
        using var deleted = await api.DeleteAsync(seller, lot);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(CatalogApi.PhotoIds(kept), api.ReadStoredPhotoIds());
    }

    [Theory]
    [InlineData(nameof(LotStatus.Draft), true)]
    [InlineData(nameof(LotStatus.Returned), true)]
    [InlineData(nameof(LotStatus.InReview), false)]
    [InlineData(nameof(LotStatus.Scheduled), false)]
    public async Task Photos_change_only_in_a_draft_or_a_returned_lot(string status, bool isAllowed)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var stranger = api.NewToken(Role.Seller);
        var lot = await api.CreateLotInAsync(Enum.Parse<LotStatus>(status), seller);
        var photo = CatalogApi.PhotoIds(lot).Single();

        using var strangeUpload = await api.UploadAsync(stranger, lot, TestPhotos.Small);
        using var strangeOrder = await api.OrderPhotosAsync(stranger, lot, photo);
        using var strangeRemoval = await api.RemovePhotoAsync(stranger, lot, photo);

        foreach (var response in new[] { strangeUpload, strangeOrder, strangeRemoval })
        {
            await response.AssertProblemAsync(HttpStatusCode.NotFound, "lot_not_found");
        }

        Assert.Equal(lot.GetRawText(), (await api.ReadOwnAsync(seller, lot)).GetRawText());
        using var order = await api.OrderPhotosAsync(seller, lot, photo);
        lot = isAllowed ? await CatalogApi.ReadOkAsync(order) : lot;
        using var removal = await api.RemovePhotoAsync(seller, lot, photo);
        using var upload = await api.UploadAsync(seller, lot, TestPhotos.Small);

        foreach (var response in new[] { order, removal, upload })
        {
            if (isAllowed)
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }
            else
            {
                await response.AssertProblemAsync(HttpStatusCode.Conflict, "lot_not_editable");
            }
        }

        Assert.Equal(
            CatalogApi.PhotoIds(await api.ReadOwnAsync(seller, lot)),
            api.ReadStoredPhotoIds());
    }

    [Theory]
    [InlineData(nameof(LotStatus.Draft), false, false)]
    [InlineData(nameof(LotStatus.InReview), false, true)]
    [InlineData(nameof(LotStatus.Returned), false, false)]
    [InlineData(nameof(LotStatus.Scheduled), true, false)]
    public async Task Photo_is_visible_only_to_those_who_see_the_lot(string status, bool isPublic, bool isInReview)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var owner = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var lot = await api.CreateLotInAsync(Enum.Parse<LotStatus>(status), owner);
        var photo = $"{CatalogApi.Id(lot)}/photos/{CatalogApi.PhotoIds(lot).Single()}/320";

        foreach (var token in new[] { null, owner, api.NewToken(Role.Seller), moderator })
        {
            using var open = await api.SendAsync(HttpMethod.Get, $"/api/lots/{photo}", token);
            await AssertPhotoAsync(open, isPublic, "public, max-age=31536000, immutable");
            Assert.Equal(isPublic ? "*" : null, GetHeader(open, HeaderNames.AccessControlAllowOrigin));
            Assert.Equal(isPublic ? "cross-origin" : "same-origin", GetHeader(open, "Cross-Origin-Resource-Policy"));
        }

        using var own = await api.SendAsync(HttpMethod.Get, $"/api/lots/mine/{photo}", owner);
        using var strange = await api.SendAsync(HttpMethod.Get, $"/api/lots/mine/{photo}", api.NewToken(Role.Seller));
        using var guest = await api.SendAsync(HttpMethod.Get, $"/api/lots/mine/{photo}");
        using var review = await api.SendAsync(HttpMethod.Get, $"/api/moderation/lots/{photo}", moderator);
        using var wrongSize = await api.SendAsync(HttpMethod.Get, $"/api/lots/mine/{photo[..^3]}321", owner);

        await AssertPhotoAsync(own, true, "private, no-store");
        await AssertPhotoAsync(strange, false);
        await guest.AssertProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        await AssertPhotoAsync(review, isInReview, "private, no-store");
        await AssertPhotoAsync(wrongSize, false);
        Assert.Equal("same-origin", GetHeader(own, "Cross-Origin-Resource-Policy"));
        Assert.Null(GetHeader(own, HeaderNames.AccessControlAllowOrigin));
    }

    [Fact]
    public async Task Links_in_responses_lead_to_photos()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var published = await api.CreateLotInAsync(LotStatus.Scheduled, seller);
        var waiting = await api.CreateLotInAsync(LotStatus.InReview, seller);

        var details = await api.ReadAsync($"/api/lots/{CatalogApi.Id(published)}");
        var summary = (await api.ReadAsync("/api/lots")).GetProperty("items")[0];
        var review = await api.ReadAsync($"/api/moderation/lots/{CatalogApi.Id(waiting)}", moderator);

        await ReadPhotoAsync(api, FirstUrl(details.GetProperty("photos")[0]), null);
        await ReadPhotoAsync(api, FirstUrl(summary.GetProperty("photo")), null);
        await ReadPhotoAsync(api, FirstUrl(review.GetProperty("photos")[0]), moderator);
    }

    [Fact]
    public async Task Public_links_use_the_photo_domain()
    {
        await using var api = await CatalogApi.StartAsync(
            stores, settings: new() { ["Catalog:Photos:PublicBaseUrl"] = "https://photos.bidhub.example/" });
        var lot = await api.CreateLotInAsync(LotStatus.Scheduled, api.NewToken(Role.Seller));

        var details = await api.ReadAsync($"/api/lots/{CatalogApi.Id(lot)}");

        Assert.StartsWith(
            "https://photos.bidhub.example/api/lots/", FirstUrl(details.GetProperty("photos")[0]), StringComparison.Ordinal);
        Assert.StartsWith("/api/lots/mine/", FirstUrl(lot.GetProperty("photos")[0]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Photo_views_and_uploads_have_their_own_limits()
    {
        await using var api = await CatalogApi.StartAsync(stores, settings: new()
        {
            ["Catalog:Photos:ViewsPerClientIp:Limit"] = "2",
            ["Catalog:Photos:UploadsPerSeller:Limit"] = "1",
        });
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateReadyLotAsync(seller);
        var url = FirstUrl(lot.GetProperty("photos")[0]);

        using var upload = await api.UploadAsync(seller, lot, TestPhotos.Small);
        await ReadPhotoAsync(api, url, seller);
        await ReadPhotoAsync(api, url, seller);
        using var view = await api.SendAsync(HttpMethod.Get, url, seller);

        await upload.AssertProblemAsync(HttpStatusCode.TooManyRequests, "rate_limited");
        await view.AssertProblemAsync(HttpStatusCode.TooManyRequests, "rate_limited");
        await api.ReadOwnAsync(seller, lot);
    }

    private static bool IsMetadata(string field) =>
        field.Contains("exif", StringComparison.Ordinal)
        || field.Contains("xmp", StringComparison.Ordinal)
        || field.Contains("iptc", StringComparison.Ordinal)
        || field.Contains("icc", StringComparison.Ordinal)
        || field == "orientation";

    private static (int Width, int Height) ReadSize(JsonElement source) =>
        (source.GetProperty("width").GetInt32(), source.GetProperty("height").GetInt32());

    private static string FirstUrl(JsonElement photo) => photo.GetProperty("sources")[0].GetProperty("url").GetString()!;

    private static async Task<byte[]> ReadPhotoAsync(CatalogApi api, string url, string? token)
    {
        using var response = await api.SendAsync(HttpMethod.Get, url, token);
        await AssertPhotoAsync(response, true);

        return await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
    }

    private static async Task AssertPhotoAsync(HttpResponseMessage response, bool isVisible, string? cache = null)
    {
        if (!isVisible)
        {
            await response.AssertProblemAsync(HttpStatusCode.NotFound, "photo_not_found");
            Assert.NotEqual(true, response.Headers.CacheControl?.Public);

            return;
        }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", GetHeader(response, HeaderNames.XContentTypeOptions));

        if (cache is not null)
        {
            Assert.Equal(
                cache.Split(", ").Order(), GetHeader(response, HeaderNames.CacheControl)!.Split(", ").Order());
        }
    }

    private static string? GetHeader(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
}
