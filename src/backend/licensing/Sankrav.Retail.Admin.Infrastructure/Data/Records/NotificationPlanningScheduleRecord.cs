namespace Sankrav.Retail.Admin.Infrastructure.Data.Records;

internal sealed class NotificationPlanningScheduleRecord
{
    public Guid AccountId { get; set; }
    public bool ChangePending { get; set; }
    public DateTimeOffset? PlanAt { get; set; }
    public long Revision { get; set; } = 1;
}
