using HelpDesk.Api.Models;
using HelpDesk.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Data;

public class HelpDeskContext : DbContext
{
    public HelpDeskContext(DbContextOptions<HelpDeskContext> options) : base(options) { }

    public DbSet<Ticket> Tickets => Set<Ticket>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.ToTable("Tickets");
            entity.HasKey(t => t.Id);

            entity.Property(t => t.Title)
                .IsRequired()
                .HasMaxLength(TicketConstants.TitleMaxLength);

            entity.Property(t => t.Description)
                .IsRequired()
                .HasMaxLength(TicketConstants.DescriptionMaxLength);

            entity.Property(t => t.Priority)
                .IsRequired()
                .HasMaxLength(TicketConstants.PriorityMaxLength);

            entity.Property(t => t.Status)
                .IsRequired()
                .HasMaxLength(TicketConstants.StatusMaxLength);

            entity.Property(t => t.RaisedBy)
                .IsRequired()
                .HasMaxLength(TicketConstants.RaisedByMaxLength);

            entity.Property(t => t.CreatedDate)
                .IsRequired();

            entity.HasIndex(t => t.Status)
                .HasDatabaseName("IX_Tickets_Status");

            entity.HasIndex(t => t.CreatedDate)
                .HasDatabaseName("IX_Tickets_CreatedDate");
        });
    }
}
