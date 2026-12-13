using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Models;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options) { }

    public DbSet<Business> Businesses { get; set; }
    public DbSet<TaskItem> Tasks { get; set; }
    public DbSet<CalendarEvent> CalendarEvents { get; set; }
    public DbSet<TimeEntry> TimeEntries { get; set; }
    public DbSet<Announcement> Announcements { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Avoid multiple cascade paths error in SQL Server
        builder.Entity<TaskItem>()
            .HasOne(t => t.AssignedTo).WithMany()
            .HasForeignKey(t => t.AssignedToId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.Entity<TaskItem>()
            .HasOne(t => t.CreatedBy).WithMany()
            .HasForeignKey(t => t.CreatedById)
            .OnDelete(DeleteBehavior.NoAction);

        builder.Entity<TimeEntry>(e =>
        {
            e.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(t => t.Business).WithMany().HasForeignKey(t => t.BusinessId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasOne(t => t.EditedBy).WithMany().HasForeignKey(t => t.EditedById)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(t => new { t.UserId, t.EndTimeUtc });
        });

        builder.Entity<Announcement>(e =>
        {
            e.HasOne(a => a.Author).WithMany().HasForeignKey(a => a.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Business).WithMany().HasForeignKey(a => a.BusinessId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(a => new { a.BusinessId, a.CreatedAtUtc });
        });
    }
}