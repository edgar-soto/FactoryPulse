using FactoryPulse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Api.Data;

public sealed class FactoryPulseDbContext(DbContextOptions<FactoryPulseDbContext> options) : DbContext(options)
{
    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<Measurement> Measurements => Set<Measurement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Equipment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasMaxLength(80);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);
        });
        modelBuilder.Entity<ImportBatch>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DatasetName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(300).IsRequired();
            entity.Property(x => x.License).HasMaxLength(80).IsRequired();
            entity.Property(x => x.MappingVersion).HasMaxLength(40).IsRequired();
        });
        modelBuilder.Entity<Measurement>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EquipmentId).HasMaxLength(80).IsRequired();
            entity.Property(x => x.MetricKey).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Unit).HasMaxLength(24).IsRequired();
            entity.Property(x => x.RecordedAt).HasColumnType("timestamp without time zone");
            entity.HasOne(x => x.Equipment).WithMany(x => x.Measurements)
                .HasForeignKey(x => x.EquipmentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ImportBatch).WithMany()
                .HasForeignKey(x => x.ImportBatchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.EquipmentId, x.MetricKey, x.RecordedAt }).IsUnique();
        });
    }
}
