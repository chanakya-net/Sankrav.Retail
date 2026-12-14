using System.Text;
using ErrorOr;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Application.Features.Shops.InvoiceFormat;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Shops.InvoiceFormat;

public sealed class ShopLogoHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    private static readonly byte[] ValidPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02, 0x03, 0x04];

    private readonly ShopSetupAccessFixture _setup = new();
    private readonly IShopInvoiceFormatSettingsRepository _repository = Substitute.For<IShopInvoiceFormatSettingsRepository>();
    private readonly ITenantFileStore _fileStore = Substitute.For<ITenantFileStore>();
    private readonly IShopLogoDimensionValidator _dimensionValidator = Substitute.For<IShopLogoDimensionValidator>();
    private readonly FixedTimeProvider _clock = new(Now);

    public ShopLogoHandlersTests()
    {
        _dimensionValidator.ValidateDimensions(Arg.Any<byte[]>()).Returns(Result.Success);
        _fileStore.ListCategoryAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<TenantFileListEntry>());
    }

    private UploadShopLogoCommandHandler CreateUploadSut() =>
        new(
            _setup.Access,
            _setup.Shops,
            _repository,
            _fileStore,
            _dimensionValidator,
            _clock,
            NullLogger<UploadShopLogoCommandHandler>.Instance);

    private RemoveShopLogoCommandHandler CreateRemoveSut() =>
        new(
            _setup.Access,
            _repository,
            _fileStore,
            _clock,
            NullLogger<RemoveShopLogoCommandHandler>.Instance);

    private GetShopLogoQueryHandler CreateGetSut() =>
        new(_setup.Access, _repository, _fileStore);

    [Fact]
    public async Task Upload_ValidatesAndStoresUploadedBytesUnchanged()
    {
        var owner = User.CreateWithEmail("owner@test.com", "hash", "Owner", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, owner, ShopRole.Owner, shop);
        byte[]? writtenBytes = null;
        _fileStore.WriteAsync(shop.Id, Arg.Any<string>(), Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                using var copy = new MemoryStream();
                call.ArgAt<Stream>(2).CopyTo(copy);
                writtenBytes = copy.ToArray();
                return Task.CompletedTask;
            });

        var result = await CreateUploadSut().HandleAsync(
            new UploadShopLogoCommand(shop.Id, owner.Id, ValidPng, "image/png", 0) { Session = session },
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.True(result.Value.HasLogo);
        Assert.True(result.Value.ShowLogo);
        Assert.Equal(1, result.Value.Version);
        Assert.Equal(ValidPng, writtenBytes);
        _repository.Received(1).Add(Arg.Is<ShopInvoiceFormatSettings>(s => s.ShopId == shop.Id && s.HasLogo));
    }

    [Fact]
    public async Task Upload_WhenDimensionsExceedLimit_RejectsWithoutWritingBlob()
    {
        var owner = User.CreateWithEmail("owner@test.com", "hash", "Owner", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, owner, ShopRole.Owner, shop);
        _dimensionValidator.ValidateDimensions(ValidPng)
            .Returns(Errors.InvoiceFormatSettings.LogoDimensionsTooLarge);

        var result = await CreateUploadSut().HandleAsync(
            new UploadShopLogoCommand(shop.Id, owner.Id, ValidPng, "image/png", 0) { Session = session },
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoDimensionsTooLarge.Code, result.FirstError.Code);
        await _fileStore.DidNotReceive().WriteAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Upload_WhenPreviousBlobCleanupThrowsProviderException_StillReturnsSuccess()
    {
        var owner = User.CreateWithEmail("owner@test.com", "hash", "Owner", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, owner, ShopRole.Owner, shop);
        var existingKey = TenantFileKeys.ShopLogo(shop.Id, Guid.NewGuid());
        var settings = ShopInvoiceFormatSettings.Create(shop.Id);
        settings.SetLogo(existingKey, "image/png", owner.Id, Now.AddHours(-1));
        _repository.GetAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(settings);
        _fileStore.DeleteAsync(shop.Id, existingKey, Arg.Any<CancellationToken>())
            .ThrowsAsync(new SimulatedStorageProviderException("Azure storage 503"));

        var result = await CreateUploadSut().HandleAsync(
            new UploadShopLogoCommand(shop.Id, owner.Id, ValidPng, "image/png", settings.Version) { Session = session },
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Version);
        Assert.True(result.Value.HasLogo);
        await _fileStore.Received(1).DeleteAsync(shop.Id, existingKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Upload_WhenVersionConflicts_DeletesNewlyUploadedBlobAndReturnsConflict()
    {
        var owner = User.CreateWithEmail("owner@test.com", "hash", "Owner", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, owner, ShopRole.Owner, shop);
        var settings = ShopInvoiceFormatSettings.Create(shop.Id);
        settings.SetLogo(TenantFileKeys.ShopLogo(shop.Id, Guid.NewGuid()), "image/png", owner.Id, Now.AddHours(-1));
        _repository.GetAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(settings);
        string? uploadedKey = null;
        _fileStore.WriteAsync(shop.Id, Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                uploadedKey = call.ArgAt<string>(1);
                return Task.CompletedTask;
            });

        var result = await CreateUploadSut().HandleAsync(
            new UploadShopLogoCommand(shop.Id, owner.Id, ValidPng, "image/png", 0) { Session = session },
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.VersionConflict.Code, result.FirstError.Code);
        Assert.NotNull(uploadedKey);
        await _fileStore.Received(1).DeleteAsync(shop.Id, uploadedKey!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Upload_WhenCallerIsNotOwner_RejectsBeforeProcessingOrWritingBlob()
    {
        var cashier = User.CreateWithEmail("cashier@test.com", "hash", "Cashier", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, cashier, ShopRole.Staff, shop);

        var result = await CreateUploadSut().HandleAsync(
            new UploadShopLogoCommand(shop.Id, cashier.Id, ValidPng, "image/png", 0) { Session = session },
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(Errors.Shop.UserIsNotOwner.Code, result.FirstError.Code);
        _dimensionValidator.DidNotReceive().ValidateDimensions(Arg.Any<byte[]>());
        await _fileStore.DidNotReceive().WriteAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Upload_SweepsStaleOrphanedLogosAndKeepsRecentInFlightUploads()
    {
        var owner = User.CreateWithEmail("owner@test.com", "hash", "Owner", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, owner, ShopRole.Owner, shop);
        var staleOrphan = TenantFileKeys.ShopLogo(shop.Id, Guid.NewGuid());
        var recentBlob = TenantFileKeys.ShopLogo(shop.Id, Guid.NewGuid());
        _fileStore.ListCategoryAsync(shop.Id, TenantFileKeys.ShopLogoCategory, Arg.Any<CancellationToken>())
            .Returns([
                new TenantFileListEntry(staleOrphan, Now.AddMinutes(-30)),
                new TenantFileListEntry(recentBlob, Now.AddMinutes(-2)),
            ]);

        var result = await CreateUploadSut().HandleAsync(
            new UploadShopLogoCommand(shop.Id, owner.Id, ValidPng, "image/png", 0) { Session = session },
            CancellationToken.None);

        Assert.False(result.IsError);
        await _fileStore.Received(1).DeleteAsync(shop.Id, staleOrphan, Arg.Any<CancellationToken>());
        await _fileStore.DidNotReceive().DeleteAsync(shop.Id, recentBlob, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remove_WhenBlobCleanupThrowsProviderException_StillReturnsSuccess()
    {
        var owner = User.CreateWithEmail("owner@test.com", "hash", "Owner", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, owner, ShopRole.Owner, shop);
        var existingKey = TenantFileKeys.ShopLogo(shop.Id, Guid.NewGuid());
        var settings = ShopInvoiceFormatSettings.Create(shop.Id);
        settings.SetLogo(existingKey, "image/png", owner.Id, Now.AddHours(-1));
        _repository.GetAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(settings);
        _fileStore.DeleteAsync(shop.Id, existingKey, Arg.Any<CancellationToken>())
            .ThrowsAsync(new SimulatedStorageProviderException("Azure storage timeout"));

        var result = await CreateRemoveSut().HandleAsync(
            new RemoveShopLogoCommand(shop.Id, owner.Id, settings.Version) { Session = session },
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.False(result.Value.HasLogo);
        Assert.Equal(2, result.Value.Version);
        await _fileStore.Received(1).DeleteAsync(shop.Id, existingKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetLogo_WhenIfNoneMatchMatchesETag_ReturnsNotModifiedWithoutReadingBlob()
    {
        var cashier = User.CreateWithEmail("cashier@test.com", "hash", "Cashier", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, cashier, ShopRole.Staff, shop);
        var key = TenantFileKeys.ShopLogo(shop.Id, Guid.NewGuid());
        var settings = ShopInvoiceFormatSettings.Create(shop.Id);
        settings.SetLogo(key, "image/png", cashier.Id, Now.AddHours(-1));
        _repository.GetAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(settings);
        var expectedETag = GetShopLogoQueryHandler.ComputeETag(key);

        var result = await CreateGetSut().HandleAsync(
            new GetShopLogoQuery(shop.Id, cashier.Id, session, $"W/{expectedETag}"),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.True(result.Value.NotModified);
        Assert.Null(result.Value.File);
        Assert.Equal(expectedETag, result.Value.ETag);
        await _fileStore.DidNotReceive().OpenReadAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetLogo_WhenETagDiffers_ReadsBlobAndReturnsETag()
    {
        var cashier = User.CreateWithEmail("cashier@test.com", "hash", "Cashier", "User");
        var shop = Shop.Create("Main Shop", "1 Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        var session = _setup.Member(shop.Id, cashier, ShopRole.Staff, shop);
        var key = TenantFileKeys.ShopLogo(shop.Id, Guid.NewGuid());
        var settings = ShopInvoiceFormatSettings.Create(shop.Id);
        settings.SetLogo(key, "image/png", cashier.Id, Now.AddHours(-1));
        _repository.GetAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(settings);
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("png"));
        await using var readResult = new TenantFileReadResult(stream, "image/png", stream.Length);
        _fileStore.OpenReadAsync(shop.Id, key, Arg.Any<CancellationToken>())
            .Returns(readResult);

        var result = await CreateGetSut().HandleAsync(
            new GetShopLogoQuery(shop.Id, cashier.Id, session, "\"stale-etag\""),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.False(result.Value.NotModified);
        Assert.NotNull(result.Value.File);
        Assert.Equal(GetShopLogoQueryHandler.ComputeETag(key), result.Value.ETag);
    }

    private sealed class SimulatedStorageProviderException(string message) : Exception(message);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
