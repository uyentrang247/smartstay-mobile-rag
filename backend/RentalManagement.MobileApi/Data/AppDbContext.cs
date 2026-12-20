using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();
    public DbSet<Hostel> Hostels => Set<Hostel>();
    public DbSet<Landmark> Landmarks => Set<Landmark>();
    public DbSet<RoomEntity> Rooms => Set<RoomEntity>();
    public DbSet<RoomImage> RoomImages => Set<RoomImage>();
    public DbSet<TenantProfile> TenantProfiles => Set<TenantProfile>();
    public DbSet<TenancyContract> TenancyContracts => Set<TenancyContract>();
    public DbSet<ContractMember> ContractMembers => Set<ContractMember>();
    public DbSet<MeterReading> MeterReadings => Set<MeterReading>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<MaintenanceTicket> MaintenanceTickets => Set<MaintenanceTicket>();
    public DbSet<MaintenanceImage> MaintenanceImages => Set<MaintenanceImage>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(x => x.Phone).IsUnique();
        model.Entity<User>().HasIndex(x => x.Email).IsUnique();
        model.Entity<Hostel>().HasIndex(x => x.LandlordId).IsUnique();
        model.Entity<RoomEntity>().HasIndex(x => new { x.HostelId, x.Code }).IsUnique();
        model.Entity<TenantProfile>().HasIndex(x => x.UserId).IsUnique();
        model.Entity<MeterReading>().HasIndex(x => new { x.ContractId, x.Year, x.Month }).IsUnique();
        model.Entity<Invoice>().HasIndex(x => x.Code).IsUnique();
        model.Entity<Invoice>().HasIndex(x => new { x.ContractId, x.Year, x.Month }).IsUnique();
        model.Entity<TenancyContract>().HasIndex(x => new { x.RoomId, x.Status });
        model.Entity<Notification>().HasIndex(x => new { x.UserId, x.IsRead });
        model.Entity<RoomImage>().HasIndex(x => x.RoomId);
        model.Entity<MaintenanceImage>().HasIndex(x => x.TicketId);

        model.Entity<Hostel>().HasOne<User>().WithOne().HasForeignKey<Hostel>(x => x.LandlordId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RoomEntity>().HasOne<Hostel>().WithMany().HasForeignKey(x => x.HostelId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RoomImage>().HasOne<RoomEntity>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<TenantProfile>().HasOne<User>().WithOne().HasForeignKey<TenantProfile>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TenancyContract>().HasOne<RoomEntity>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TenancyContract>().HasOne<User>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TenancyContract>().HasOne<User>().WithMany().HasForeignKey(x => x.LandlordId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ContractMember>().HasOne<TenancyContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<MeterReading>().HasOne<TenancyContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Invoice>().HasOne<TenancyContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Invoice>().HasOne<MeterReading>().WithMany().HasForeignKey(x => x.MeterReadingId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<MaintenanceTicket>().HasOne<TenancyContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<MaintenanceImage>().HasOne<MaintenanceTicket>().WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<Notification>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
