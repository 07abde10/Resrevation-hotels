using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DarAtlas.Core.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public static AppDbContext CreateDefault()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(AppPaths.ConnectionString,
                s => s.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
            .Options;
        return new AppDbContext(options);
    }

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<RoomImage> RoomImages => Set<RoomImage>();
    public DbSet<SeasonalRate> SeasonalRates => Set<SeasonalRate>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomClosure> RoomClosures => Set<RoomClosure>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // SQLite has no decimal type: store amounts as REAL so sums and ordering work in SQL.
        builder.Properties<decimal>().HaveConversion<double>();
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Employee>().HasIndex(e => e.Username).IsUnique();
        m.Entity<Client>().HasIndex(c => c.Email).IsUnique();
        m.Entity<Room>().HasIndex(r => r.Number).IsUnique();
        m.Entity<Reservation>().HasIndex(r => r.Reference).IsUnique();
        m.Entity<Reservation>().HasIndex(r => new { r.RoomId, r.CheckIn, r.CheckOut });

        m.Entity<Reservation>()
            .HasOne(r => r.Client).WithMany(c => c.Reservations)
            .HasForeignKey(r => r.ClientId).OnDelete(DeleteBehavior.Restrict);

        m.Entity<Reservation>()
            .HasOne(r => r.Room).WithMany(r => r.Reservations)
            .HasForeignKey(r => r.RoomId).OnDelete(DeleteBehavior.Restrict);

        m.Entity<Room>()
            .HasOne(r => r.RoomType).WithMany(t => t.Rooms)
            .HasForeignKey(r => r.RoomTypeId).OnDelete(DeleteBehavior.Restrict);

        m.Entity<RoomImage>()
            .HasOne(i => i.RoomType).WithMany(t => t.Images)
            .HasForeignKey(i => i.RoomTypeId).OnDelete(DeleteBehavior.Cascade);

        m.Entity<SeasonalRate>()
            .HasOne(r => r.RoomType).WithMany(t => t.Rates)
            .HasForeignKey(r => r.RoomTypeId).OnDelete(DeleteBehavior.Cascade);

        m.Entity<RoomClosure>()
            .HasOne(c => c.Room).WithMany(r => r.Closures)
            .HasForeignKey(c => c.RoomId).OnDelete(DeleteBehavior.Cascade);

        m.Entity<Payment>()
            .HasOne(p => p.Reservation).WithMany(r => r.Payments)
            .HasForeignKey(p => p.ReservationId).OnDelete(DeleteBehavior.Cascade);
    }
}
