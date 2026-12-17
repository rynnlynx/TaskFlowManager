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
    public DbSet<TaskComment> TaskComments { get; set; }
    public DbSet<TaskAttachment> TaskAttachments { get; set; }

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

        builder.Entity<TaskComment>(e =>
        {
            e.HasOne(c => c.TaskItem).WithMany().HasForeignKey(c => c.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Author).WithMany().HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(c => c.TaskItemId);
        });

        builder.Entity<TaskAttachment>(e =>
        {
            e.HasOne(a => a.TaskItem).WithMany().HasForeignKey(a => a.TaskItemId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.UploadedBy).WithMany().HasForeignKey(a => a.UploadedById)
                .OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(a => a.TaskItemId);
        });

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.DateJoinedUtc).HasDefaultValueSql("GETUTCDATE()");
            e.Property(u => u.Salary).HasPrecision(18, 2);
            e.Property(u => u.Address).HasMaxLength(250);
            e.Property(u => u.EmploymentStatus).HasMaxLength(20).HasDefaultValue("Active");
            e.Property(u => u.ProfilePicture).HasMaxLength(64);
        });
    }
}