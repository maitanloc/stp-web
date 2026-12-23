using Microsoft.EntityFrameworkCore;
using Stp.Core.Domain;

namespace Stp.Infrastructure.Persistence;

/// <summary>
/// DbContext chính cho database StpArchive trên SQL Server.
/// Toàn bộ cấu hình bảng nằm trong thư mục <c>Configurations</c>.
/// </summary>
public sealed class StpDbContext : DbContext
{
    public StpDbContext(DbContextOptions<StpDbContext> options)
        : base(options)
    {
    }

    public DbSet<ArchiveWorkbook> ArchiveWorkbooks => Set<ArchiveWorkbook>();

    public DbSet<ArchiveYear> ArchiveYears => Set<ArchiveYear>();

    public DbSet<Dossier> Dossiers => Set<Dossier>();

    public DbSet<DocumentLine> DocumentLines => Set<DocumentLine>();

    public DbSet<PrintPreset> PrintPresets => Set<PrintPreset>();

    public DbSet<BatchJob> BatchJobs => Set<BatchJob>();

    public DbSet<BatchJobItem> BatchJobItems => Set<BatchJobItem>();

    public DbSet<JobLog> JobLogs => Set<JobLog>();

    public DbSet<MacroVersion> MacroVersions => Set<MacroVersion>();

    public DbSet<SyncSession> SyncSessions => Set<SyncSession>();

    public DbSet<SyncChange> SyncChanges => Set<SyncChange>();

    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    public DbSet<StpUser> StpUsers => Set<StpUser>();

    public DbSet<SummaryDraft> SummaryDrafts => Set<SummaryDraft>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<DossierComment> DossierComments => Set<DossierComment>();

    public DbSet<VoiceMemory> VoiceMemories => Set<VoiceMemory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<EntryData>(b =>
        {
            b.Property(x => x.Kind).HasMaxLength(16);
            b.HasKey(x => new { x.UserId, x.Kind, x.ItemId });
            b.HasIndex(x => new { x.UserId, x.Kind, x.SavedUtc });
        });
        modelBuilder.Entity<EntryVersion>(b =>
        {
            b.Property(x => x.TemplateId).HasMaxLength(64);
            b.HasKey(x => new { x.TemplateId, x.Version });
        });
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StpDbContext).Assembly);
    }
}
