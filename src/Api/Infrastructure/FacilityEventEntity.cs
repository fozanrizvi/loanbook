using Loanbook.Api.Domain;

namespace Loanbook.Api.Infrastructure;

public sealed class FacilityEventEntity
{
    public Guid Id { get; set; }
    public Guid FacilityId { get; set; }
    public FacilityEventType Type { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; }

    public FacilityEvent ToDomain() => new(Type, Date, Amount);
}
