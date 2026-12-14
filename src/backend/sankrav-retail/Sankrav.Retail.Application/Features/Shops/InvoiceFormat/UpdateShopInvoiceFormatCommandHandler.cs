using ErrorOr;
using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed class UpdateShopInvoiceFormatCommandValidator : AbstractValidator<UpdateShopInvoiceFormatCommand>
{
    public UpdateShopInvoiceFormatCommandValidator()
    {
        RuleFor(command => command.ExpectedVersion)
            .GreaterThanOrEqualTo(0);

        RuleFor(command => command.Template)
            .Must(template => template is not null && ShopInvoiceFormatSettings.AllowedTemplates.Contains(template))
            .WithErrorCode(Errors.InvoiceFormatSettings.TemplateInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.TemplateInvalid.Description);

        RuleFor(command => command.NormalTemplate)
            .Must(template => template is null || ShopInvoiceFormatSettings.AllowedNormalTemplates.Contains(template))
            .WithErrorCode(Errors.InvoiceFormatSettings.NormalTemplateInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.NormalTemplateInvalid.Description);

        RuleFor(command => command.ThermalTemplate)
            .Must(template => template is null || ShopInvoiceFormatSettings.AllowedThermalTemplates.Contains(template))
            .WithErrorCode(Errors.InvoiceFormatSettings.ThermalTemplateInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.ThermalTemplateInvalid.Description);

        RuleFor(command => command.DefaultPrintMode)
            .Must(mode => mode is null || ShopInvoiceFormatSettings.AllowedPrintModes.Contains(mode))
            .WithErrorCode(Errors.InvoiceFormatSettings.DefaultPrintModeInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.DefaultPrintModeInvalid.Description);

        RuleFor(command => command.AccentColor)
            .Must(color => !string.IsNullOrWhiteSpace(color) && ShopInvoiceFormatSettings.AllowedAccentColors.Contains(color.Trim()))
            .WithErrorCode(Errors.InvoiceFormatSettings.AccentColorInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.AccentColorInvalid.Description);

        RuleFor(command => command.ThermalWidthMm)
            .Must(width => width is ShopInvoiceFormatSettings.ThermalWidth58Mm or ShopInvoiceFormatSettings.ThermalWidth80Mm)
            .WithErrorCode(Errors.InvoiceFormatSettings.ThermalWidthInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.ThermalWidthInvalid.Description);

        RuleFor(command => command.LogoSize)
            .Must(size => size is not null && ShopInvoiceFormatSettings.AllowedLogoSizes.Contains(size))
            .WithErrorCode(Errors.InvoiceFormatSettings.LogoSizeInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.LogoSizeInvalid.Description);

        RuleFor(command => command.LogoAlignment)
            .Must(align => align is not null && ShopInvoiceFormatSettings.AllowedLogoAlignments.Contains(align))
            .WithErrorCode(Errors.InvoiceFormatSettings.LogoAlignmentInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.LogoAlignmentInvalid.Description);

        RuleFor(command => command.ShopTagline)
            .Must(value => value is null || !ShopInvoiceFormatSettings.ContainsDisallowedControlCharacter(value))
            .WithErrorCode(Errors.InvoiceFormatSettings.ShopTaglineInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.ShopTaglineInvalid.Description)
            .Must(value => value is null || value.Trim().Length <= ShopInvoiceFormatSettings.MaxShopTaglineLength)
            .WithErrorCode(Errors.InvoiceFormatSettings.ShopTaglineTooLong.Code)
            .WithMessage(Errors.InvoiceFormatSettings.ShopTaglineTooLong.Description);

        RuleFor(command => command.UpiId)
            .Must(value => value is null
                || (value.Trim().Length <= ShopInvoiceFormatSettings.MaxUpiIdLength
                    && !ShopInvoiceFormatSettings.ContainsDisallowedControlCharacter(value)
                    && !value.Trim().Any(char.IsWhiteSpace)))
            .WithErrorCode(Errors.InvoiceFormatSettings.UpiIdInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.UpiIdInvalid.Description);

        RuleFor(command => command.FooterNote)
            .Must(value => value is null || !ShopInvoiceFormatSettings.ContainsDisallowedControlCharacter(value, allowNewLines: true))
            .WithErrorCode(Errors.InvoiceFormatSettings.FooterNoteInvalid.Code)
            .WithMessage(Errors.InvoiceFormatSettings.FooterNoteInvalid.Description)
            .Must(value => value is null || value.Trim().Length <= ShopInvoiceFormatSettings.MaxFooterNoteLength)
            .WithErrorCode(Errors.InvoiceFormatSettings.FooterNoteTooLong.Code)
            .WithMessage(Errors.InvoiceFormatSettings.FooterNoteTooLong.Description);
    }
}

public sealed class UpdateShopInvoiceFormatCommandHandler(
    ShopSetupAccess access,
    IShopInvoiceFormatSettingsRepository repository,
    TimeProvider timeProvider)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.BasicShopSetup)]
    public Task<ErrorOr<ShopInvoiceFormatSettingsDto>> HandleAsync(
        UpdateShopInvoiceFormatCommand command,
        CancellationToken ct) =>
        access.WriteAsync(
            command.Session,
            command.ActorUserId,
            command.ShopId,
            LicenceAction.BasicShopSetup,
            (_, lease, token) => WriteAsync(command, lease, token),
            ct);
#pragma warning restore CA1062

    private async Task<ErrorOr<ShopInvoiceFormatSettingsDto>> WriteAsync(
        UpdateShopInvoiceFormatCommand command,
        ShopLicenceLease lease,
        CancellationToken ct)
    {
        var saved = await repository.GetAsync(command.ShopId, ct);
        if (ShopSetupAccess.Denial(lease.CurrentDecision(), allowSetup: true, allowRecovery: true) is { } denial)
        {
            return denial;
        }

        var settings = saved ?? ShopInvoiceFormatSettings.Create(command.ShopId);
        if (command.ExpectedVersion != settings.Version)
        {
            return Errors.InvoiceFormatSettings.VersionConflict;
        }

        var now = timeProvider.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));

        var update = new ShopInvoiceFormatUpdate(
            command.Template,
            command.AccentColor,
            command.ThermalWidthMm,
            command.ShowLogo,
            command.LogoSize,
            command.LogoAlignment,
            command.ThermalMonochromeLogo,
            command.ShowHsnSummary,
            command.ShowBuyerDetails,
            command.ShowPaymentDetails,
            command.ShowSignatory,
            command.ShopTagline,
            command.UpiId,
            command.FooterNote,
            command.NormalTemplate,
            command.ThermalTemplate,
            command.DefaultPrintMode);

        var changed = settings.UpdatePreferences(update, command.ActorUserId, now);
        if (changed.IsError)
        {
            return changed.Errors;
        }

        if (changed.Value && saved is null)
        {
            repository.Add(settings);
        }

        return ShopInvoiceFormatSettingsDto.From(command.ShopId, settings);
    }
}
