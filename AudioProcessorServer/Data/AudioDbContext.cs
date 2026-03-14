using Microsoft.EntityFrameworkCore;

namespace AudioProcessorServer.Data;

public class AudioDbContext : DbContext
{
    public AudioDbContext(DbContextOptions<AudioDbContext> options)
        : base(options)
    {
    }

    public DbSet<AudioFile> AudioFiles { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AudioFile>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UploadedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });
    }
}