namespace FactoryPulse.Api.Models;

public sealed class Equipment
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ICollection<Measurement> Measurements { get; set; } = new List<Measurement>();
}
